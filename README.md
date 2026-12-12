# FPS Demo —— 基于 Unity 的 FPS 射击原型

一个可玩的单机 FPS 射击原型，重点不在单点玩法，而在把「输入 → 角色 → 武器 → 战斗 → 表现 → UI」串成一条完整链路，并用事件总线、轻量级 MVC 和对象池把各模块解耦。

- 引擎：Unity 2022.3 LTS
- 语言：C#
- 输入：Unity Input System
- 数据：ScriptableObject / Addressables
- 其他：NavMesh、XLua（热更新探索）

## 功能

**角色与输入**

- `CharacterController` 驱动移动、重力、地面检测、跳跃与下蹲，`PlayerController` 统一处理相机旋转与鼠标锁定
- `InputManager` 将 InputAction 回调封装为事件数据，通过事件总线发布，玩法层与输入设备解耦

**武器系统**

- `WeaponData`（ScriptableObject）集中配置伤害、射程、弹夹容量、备弹量、弹丸数量、散布角、后坐力、音效路径和 UI 图标
- `GunBase` 作为所有武器的基类，统一实现开火、换弹、空仓换弹、检视、弹药状态维护和 UI 数据组装
- 18 把武器，分属 7 类：突击步枪、冲锋枪、手枪、霰弹枪、狙击枪、榴弹发射器、火箭筒，具体类只覆盖差异数据与模型

**三槽位武器库**

- `PlayerWeaponManager` 采用武器库模式：武器对象常驻 `INVENTORY` 节点，主 / 副 / 特殊三个槽位只保存引用
- 切枪通过 `SetActive` 激活目标对象，不重复实例化，保留挂点、动画和弹药状态
- 丢枪生成 `GroundWeaponPickup` 记录武器 ID 与弹药；拾取时从武器库找回实例并恢复弹药

**战斗与反馈**

- 命中判定使用 `Physics.Raycast`，霰弹枪通过多发弹丸与随机散布实现范围伤害
- 命中后发布 `OnBulletHit` 事件，`DamageManager` 沿父链查找 `IDamageable` 并结算伤害
- 枪口火焰、弹着点、音效等高频对象由对象池统一获取与回收

**UI 与框架**

- 轻量级 MVC：`BasePanel` 管理视图生命周期，`BaseModel` 保存数据，`BaseController` 响应事件并刷新界面
- `GameEventBus` 以事件类型为键、泛型订阅/发布，模块之间不直接持有引用
- `PoolManager` 统一管理 GameObject / 特效 / UI 对象池

**其他**

- 敌人使用 NavMesh 实现基础的巡逻与追击
- 接入 XLua 与 Addressables，探索热更新与资源分包流程

## 快速开始

1. 使用 Unity Hub 安装 **Unity 2022.3 LTS**
2. 用 Unity 打开本仓库根目录
3. 打开 `Assets/Scenes/SampleScene.unity`
4. 点击 Play

## 操作

| 操作 | 按键 |
| --- | --- |
| 移动 | W / A / S / D |
| 视角 | 鼠标 |
| 跳跃 | Space |
| 冲刺 | Shift |
| 下蹲 | C |
| 开火 | 鼠标左键 |
| 瞄准 | 鼠标右键 |
| 换弹 | R |
| 检视武器 | T |
| 切换武器 | 鼠标滚轮 |
| 丢弃武器 | X |
| 交互 / 拾取 | E |
| 暂停 | P |

键位定义见 `Assets/Scripts/ProjectBase/Input/PlayerInput.inputactions`。

## 项目结构

```
Assets/Scripts
├─ GamePlay                 玩法层
│  ├─ AI                    敌人 AI（NavMesh）
│  ├─ Damage                伤害结算（DamageManager、IDamageable）
│  ├─ GameManager           游戏入口与全局管理
│  ├─ Guns                  武器基类与 18 把具体武器（guns/）
│  ├─ Interaction           交互与拾取（PickUp）
│  ├─ Player                玩家控制与武器库管理
│  ├─ PlayerAnimation       动画驱动
│  ├─ Sound                 音效
│  └─ VFX                   特效（枪口火焰、弹着点）
├─ ProjectBase              框架层
│  ├─ Base                  管理器基类（BaseManager）
│  ├─ Event                 事件总线与事件数据
│  ├─ Input                 Input System 封装
│  ├─ Mono                  通用 MonoBehaviour
│  ├─ Pool                  对象池
│  ├─ ResLoad               资源加载
│  ├─ Scenes                场景管理
│  ├─ Sound                 音频框架
│  └─ UI                    MVC 基类与武器 UI
└─ Tools                    编辑器工具
```

## 架构说明

- **分层**：表现层（UI / 动画 / 音效 / 特效）通过事件订阅状态；玩法层只依赖框架能力；框架层提供事件、MVC、对象池、资源与场景管理；数据层保存 WeaponData、预制体、动画与音效资源。
- **事件流**：一次射击中，输入层发布 `OnShoot`；`GunBase` 产生 `OnShooted`（特效、音效）与 `OnBulletHit`（伤害）；武器状态变化通过 `OnWeaponUIUpdate` 推给武器 UI。
- **数据驱动**：新增武器只需新建 WeaponData 资源并配置模型与表现资源，射击主流程复用 `GunBase`。

## 已知限制

- 子弹采用射线检测，没有真实弹道与延迟命中
- 血量、死亡、胜负条件与完整战斗闭环尚未全部实现
- 敌人 AI 与关卡内容较为基础
- Addressables 与 XLua 仍处于初步接入阶段

## 作者

杨日华 · GitHub [@platinumyrh](https://github.com/platinumyrh)
