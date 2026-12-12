using UnityEngine;

public class PlayerController : MonoBehaviour
{
    private Camera playerCamera;
    private Animator animator;
    private PlayerAnimationController animationController; // 引用子对象上的动画控制器
    private CharacterMovement movement;               // 移动组件（CC 物理 + 动画驱动）

    [Header("视角设置")]
    [SerializeField] private float mouseSensitivity = 1.0f; // 鼠标灵敏度系数
    [SerializeField] private float minPitch = -85f;         // 抬头最大角度
    [SerializeField] private float maxPitch = 85f;          // 低头最大角度

    [Header("移动设置")]
    [SerializeField] private bool isRunning;           // 是否正在奔跑
    private Vector2 currentInputMove; // 缓存当前的移动输入，在 Update 中统一处理

    [Header("下蹲设置")]
    [SerializeField] private Transform cameraTransform;

    [Header("战斗相关")]
    [SerializeField] private bool isAiming = false;
    [SerializeField] private bool isShooting = false;
    [SerializeField] private float fireRate = 0.1f; // 射击间隔（秒），0.1秒一发等于每分钟600发
    private float fireTimer = 0f; // 射击冷却计时器

    [Header("交互相关")]
    private InteractionDetector interactionDetector;

    [Header("第三人称身体")]
    [SerializeField] private Transform bodyTransform;

    [Header("后坐力管理器")]
    private RecoilController recoilController;

    public GunBase currentWeapon { get; set; }
    private float cameraPitch = 0f;       // 累积相机的上下旋转量
    private bool isCursorLocked = true;   // 鼠标锁定状态变量

    private void Awake()
    {
        InputManager.GetInstance().Initialize();
    }
    private void Start()
    {
        playerCamera = GetComponentInChildren<Camera>();
        animator = GetComponentInChildren<Animator>();
        animationController = GetComponentInChildren<PlayerAnimationController>();
        movement = GetComponent<CharacterMovement>();
        interactionDetector = GetComponent<InteractionDetector>();
        recoilController = GetComponent<RecoilController>();

        if (cameraTransform == null) cameraTransform = playerCamera.transform;

        SetCursorState(true); // 游戏开始时默认锁定鼠标

        isAiming = false;
        isShooting = false;
        isRunning = false;

        if (bodyTransform != null)
        {
            int localBodyLayer = LayerMask.NameToLayer("LocalBody");
            SetLayerRecursive(bodyTransform, localBodyLayer);
        }
    }
    private void OnEnable()
    {
        //订阅输入事件
        GameEventBus.GetInstance().Subscribe<InputEventData>(GameEventType.OnMoveInput, OnMove);
        GameEventBus.GetInstance().Subscribe<InputEventData>(GameEventType.OnMoveCanceled, OnMove); 
        GameEventBus.GetInstance().Subscribe<InputActionData>(GameEventType.OnJumpInput, OnJump);
        GameEventBus.GetInstance().Subscribe<InputHoldingData>(GameEventType.OnShoot, OnShootChange);
        GameEventBus.GetInstance().Subscribe<InputLookData>(GameEventType.OnLookInput, OnLook);
        GameEventBus.GetInstance().Subscribe<InputHoldingData>(GameEventType.OnRunInput, OnRun);
        GameEventBus.GetInstance().Subscribe<InputActionData>(GameEventType.OnReload, OnReload);
        GameEventBus.GetInstance().Subscribe<InputHoldingData>(GameEventType.OnAim, OnAimChange);
        GameEventBus.GetInstance().Subscribe<InputActionData>(GameEventType.OnInspect, OnInspect);
        GameEventBus.GetInstance().Subscribe<InputActionData>(GameEventType.OnCrouchInput, OnCrouch);
        GameEventBus.GetInstance().Subscribe<InputActionData>(GameEventType.OnDropInput, OnDropWeapon);
        GameEventBus.GetInstance().Subscribe<InputActionData>(GameEventType.OnInteractInput, OnInteract);

        GameEventBus.GetInstance().Subscribe<InputActionData>(GameEventType.OnReloadComplete, HandleReloadCompleteLogic);

    }
    private void OnDisable()
    {
        // 取消订阅，防止内存泄漏
        GameEventBus.GetInstance().Unsubscribe<InputEventData>(GameEventType.OnMoveInput, OnMove);
        GameEventBus.GetInstance().Unsubscribe<InputEventData>(GameEventType.OnMoveCanceled, OnMove);
        GameEventBus.GetInstance().Unsubscribe<InputActionData>(GameEventType.OnJumpInput, OnJump);
        GameEventBus.GetInstance().Unsubscribe<InputHoldingData>(GameEventType.OnShoot, OnShootChange);
        GameEventBus.GetInstance().Unsubscribe<InputLookData>(GameEventType.OnLookInput, OnLook);
        GameEventBus.GetInstance().Unsubscribe<InputHoldingData>(GameEventType.OnRunInput, OnRun);
        GameEventBus.GetInstance().Unsubscribe<InputActionData>(GameEventType.OnReload, OnReload);
        GameEventBus.GetInstance().Unsubscribe<InputHoldingData>(GameEventType.OnAim, OnAimChange);
        GameEventBus.GetInstance().Unsubscribe<InputActionData>(GameEventType.OnInspect, OnInspect);
        GameEventBus.GetInstance().Unsubscribe<InputActionData>(GameEventType.OnCrouchInput, OnCrouch);
        GameEventBus.GetInstance().Unsubscribe<InputActionData>(GameEventType.OnDropInput, OnDropWeapon);
        GameEventBus.GetInstance().Unsubscribe<InputActionData>(GameEventType.OnInteractInput, OnInteract);

        GameEventBus.GetInstance().Unsubscribe<InputActionData>(GameEventType.OnReloadComplete, HandleReloadCompleteLogic);
    }

    private void Update()
    {
        //if (Input.GetKeyDown(KeyCode.O))
        //{
        //    UIManager.GetInstance().ShowSimplePanel("Interaction", UI_Layer.System);
        //}
        //if (Input.GetKeyDown(KeyCode.P))
        //{
        //    UIManager.GetInstance().HideSimplePanel("Interaction");
        //}

       
        // 监听 Esc 键切换鼠标锁定状态
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            SetCursorState(!isCursorLocked);
        }

        // 测试卸载输入系统
        if (Input.GetKeyDown(KeyCode.U))
        {
            InputManager.GetInstance().Dispose();
            Debug.Log("输入系统已卸载");
        }

        // 处理全自动连续射击的计时器
        if (fireTimer > 0f)
        {
            fireTimer -= Time.deltaTime;
        }

        // 【核心修正】：如果正在换弹或检视，即使按住开火键，也绝对不能执行开火逻辑
        bool canFire = currentWeapon != null && !currentWeapon.isReloading && !currentWeapon.isInspecting;

        if (isShooting && fireTimer <= 0f && canFire)
        {
            HandleContinuousShooting();
        }

        // 后坐力平滑消费（每帧 apply delta，即使鼠标没动也生效）
        if (recoilController != null)
        {
            Vector2 recoilDelta = recoilController.ConsumeDelta();
            if (recoilDelta != Vector2.zero)
            {
                cameraPitch -= recoilDelta.x;
                cameraPitch = Mathf.Clamp(cameraPitch, minPitch, maxPitch);
                transform.Rotate(Vector3.up * -recoilDelta.y);
                animator.transform.localRotation = Quaternion.Euler(cameraPitch, 0f, 0f);
            }
        }

        movement.Tick(currentInputMove, isRunning, isAiming);
    }

    private void OnMove(InputEventData data)
    {
        //  Debug.Log($"移动方向: {data.MoveDirection}");
        // 处理移动逻辑...
        //后面要改成角色控制器的移动，这里先简单实现
        // transform.Translate(new Vector3(data.MoveDirection.x, 0, data.MoveDirection.y) * Time.deltaTime * 5f);
        currentInputMove = data.MoveDirection;
    }

    private void OnJump(InputActionData data)
    {
        movement.Jump();
    }
    private void OnRun(InputHoldingData data)
    {
        // 拦截：如果玩家正在瞄准，或者正在换弹/检视，不能进入奔跑状态
        bool canRun = !isAiming && (currentWeapon == null || (!currentWeapon.isReloading && !currentWeapon.isInspecting));

        if (canRun)
        {
            isRunning = data.IsHolding;
        }
        else
        {
            isRunning = false;
        }
    }
    private void OnCrouch(InputActionData data)
    {
        movement.ToggleCrouch();
    }


    private void OnInteract(InputActionData data)
    {
        interactionDetector.TryInteract(this);
    }


    private void OnDropWeapon(InputActionData data)
    {
        if (currentWeapon == null) return;

        // 安全检查：切枪/换弹/检视中不能丢（防止状态错乱）
        if (currentWeapon.isReloading || currentWeapon.isInspecting) return;

        // 调用 WeaponManager 的丢枪方法
        var weaponManager = GetComponent<PlayerWeaponManager>();
        weaponManager?.DropCurrentWeapon();
    }

    #region 枪械相关逻辑
    public void OnShoot(InputActionData data)
    {
       // Debug.Log($"玩家控制器接收到射击事件，动作名称：{data.ActionName}");
    }

    public void OnShootChange(InputHoldingData data)
    {
        isShooting = data.IsHolding; // 这里的 IsRunning 代表按键是否按住
        if (!isShooting)
        {
            //Debug.Log("停止射击");
            animationController.StopShoot(); // 可选：通知动画停止
        }
    }

    // 执行单发开火逻辑
    private void HandleContinuousShooting()
    {
        if (currentWeapon == null) return;

        // 状态互斥拦截：换弹或检视时，禁止开火
        if (currentWeapon.isReloading || currentWeapon.isInspecting) return;

        // 动作冲突打断：如果在开火时玩家正在奔跑，强制中止奔跑状态（开火权重更高）
        if (isRunning)
        {
            isRunning = false;
        }

        fireTimer = fireRate; // 重置冷却

        // 触发开火动画与枪械逻辑
        if (!currentWeapon.isEmpty)
        {
            animationController.ApplyShoot();
            currentWeapon.FireWeapon();
        }
        else
        {
            //Debug.Log($"[射击] {currentWeapon.gameObject.name} 弹夹空了！");
            // 自动触发换弹（可选体验优化）：
            // OnReload(new InputActionData("AutoReload")); 
        }
    }

    public void OnReload(InputActionData data)
    {
        if (currentWeapon == null) return;

        // 满弹 / 没备弹 / 已在换弹 / 检视中 → 不换
        if (currentWeapon.isReloading || currentWeapon.isInspecting) return;
        if (currentWeapon.GetCurrentAmmoInClip() >= currentWeapon.GetMaxAmmoInClip()) return;
        if (currentWeapon.GetTotalAmmo() <= 0) return;

        if (isAiming)
        {
            isAiming = false;
            animationController.ApplyAim(false);
        }

        currentWeapon.ReloadWeapon();
        animationController.ApplyReload(currentWeapon.isEmpty);
    }

    public void OnAim(InputActionData data)
    {
       // Debug.Log($"玩家控制器接收到瞄准事件，动作名称：{data.ActionName}");
        animationController.ApplyAim(isAiming); // 触发瞄准动画
    }

    public void OnAimChange(InputHoldingData data)
    {
        // 如果玩家正在全力奔跑，或者武器正在换弹/检视，直接拦截瞄准输入
        if (currentWeapon != null && (currentWeapon.isReloading || currentWeapon.isInspecting))
        {
            isAiming = false;
            animationController.ApplyAim(false);
            return;
        }

        // 如果按住瞄准时在奔跑，瞄准会打断奔跑
        isAiming = data.IsHolding;
        if (isAiming && isRunning)
        {
            isRunning = false; // 瞄准打断奔跑
        }

        animationController.ApplyAim(isAiming);
    }

    public void OnInspect(InputActionData data)
    {
      //  Debug.Log($"玩家控制器接收到检查枪械事件，动作名称：{data.ActionName}");
      animationController.ApplyInspect(); // 触发检查枪械动画
    }

    #endregion

    #region 枪械动画事件回调
    private void HandleReloadCompleteLogic(InputActionData data)
    {
        if (currentWeapon != null)
        {
            currentWeapon.OnReloadComplete();
        }
        
    }
    #endregion
    /// <summary>
    /// 处理视角调整逻辑
    /// </summary>
    private void OnLook(InputLookData data)
    {
        if (!isCursorLocked) return;
        if (animator == null) return;

        float mouseX = data.LookDelta.x * mouseSensitivity * 0.1f;
        float mouseY = data.LookDelta.y * mouseSensitivity * 0.1f;

        transform.Rotate(Vector3.up * mouseX);

        cameraPitch -= mouseY;
        cameraPitch = Mathf.Clamp(cameraPitch, minPitch, maxPitch);

        animator.transform.localRotation = Quaternion.Euler(cameraPitch, 0f, 0f);
    }

    /// <summary>
    /// 统一控制鼠标状态的方法
    /// </summary>
    private void SetCursorState(bool locked)
    {
        isCursorLocked = locked;

        if (locked)
        {
            Cursor.lockState = CursorLockMode.Locked; // 锁定鼠标到屏幕中心并自动隐藏
            Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;   // 解除锁定
            Cursor.visible = true;                    // 显示鼠标
        }
    }

    private void SetLayerRecursive(Transform t, int layer)
    {
        t.gameObject.layer = layer;
        foreach (Transform child in t)
            SetLayerRecursive(child, layer);
    }

}

