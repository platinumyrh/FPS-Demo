using System;
using System.Text;
using UnityEngine;
using UnityEngine.Events;
using XLua;

/// <summary>
/// Lua 统一管理器：管理 LuaEnv 生命周期，提供脚本加载和执行接口。
/// 使用 BaseManager 单例模式，通过 MonoManager 驱动 Update。
/// Lua 脚本放在 Resources/LuaScripts/LuaTxt/ 下，通过 require 加载。
/// </summary>
public class LuaManager : BaseManager<LuaManager>
{
    private const string LuaRootPath = "LuaScripts/LuaTxt";

    private LuaEnv luaEnv;
    private UnityAction tickAction;

    public LuaManager()
    {
        luaEnv = new LuaEnv();

        // 自定义 Loader：从 Resources 目录加载 .lua.txt 文件
        luaEnv.AddLoader(CustomLuaLoader);

        // 通过 MonoManager 驱动 luaenv.Tick()
        tickAction = () =>
        {
            if (luaEnv != null)
                luaEnv.Tick();
        };
        MonoManager.GetInstance().AddUpdateListener(tickAction);
    }

    /// <summary>释放 LuaEnv，取消 Tick</summary>
    public void Dispose()
    {
        if (tickAction != null)
        {
            MonoManager.GetInstance().RemoveUpdateListener(tickAction);
            tickAction = null;
        }

        luaEnv?.Dispose();
        luaEnv = null;
    }

    /// <summary>全局 LuaEnv 实例（供高级用法直接访问）</summary>
    public LuaEnv Env => luaEnv;

    private byte[] CustomLuaLoader(ref string filename)
    {
        string path = $"{LuaRootPath}/{filename}";
        TextAsset asset = Resources.Load<TextAsset>(path);
        if (asset != null)
            return Encoding.UTF8.GetBytes(asset.text);

        path = $"{LuaRootPath}/{filename}.lua";
        asset = Resources.Load<TextAsset>(path);
        if (asset != null)
            return Encoding.UTF8.GetBytes(asset.text);

        return null;
    }

    private static LuaManager Inst => GetInstance();

    /// <summary>
    /// 执行一段 Lua 代码字符串
    /// </summary>
    public static void DoString(string script)
    {
        Inst.luaEnv?.DoString(script);
    }

    /// <summary>
    /// require 一个 Lua 模块（对应 Resources/{LuaRootPath}/ 下的 .lua.txt 文件，不带扩展名）
    /// 示例：LuaManager.Require("hello") → 加载 Resources/LuaScripts/LuaTxt/hello.lua.txt
    /// </summary>
    public static object[] Require(string moduleName)
    {
        return Inst.luaEnv?.DoString($"return require('{moduleName}')");
    }

    /// <summary>
    /// 调用 Lua 全局函数
    /// </summary>
    public static object[] CallFunction(string funcName, params object[] args)
    {
        Inst.luaEnv.Global.Get(funcName, out LuaFunction func);
        if (func == null)
        {
            Debug.LogError($"[LuaManager] 找不到 Lua 全局函数: {funcName}");
            return null;
        }
        return func.Call(args);
    }

    /// <summary>手动触发 Lua GC</summary>
    public static void FullGc()
    {
        Inst.luaEnv?.FullGc();
    }
}
