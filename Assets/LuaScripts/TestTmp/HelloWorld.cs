using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using XLua;

public class HelloWorld : MonoBehaviour
{
    // Start is called before the first frame update
    

    LuaEnv luaEnv = new LuaEnv();
    void Start()
    {
        luaEnv.DoString("print('Hello World')");
        LuaManager.Require("hello");




    }

    // Update is called once per frame
    void Update()
    {
        
    }
}
