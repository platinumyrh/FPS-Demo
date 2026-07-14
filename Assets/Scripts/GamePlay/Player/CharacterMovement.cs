using UnityEngine;

/// <summary>
/// 角色移动组件：封装 CharacterController 物理、重力、跳跃、下蹲、落地检测和动画驱动。
/// 玩家和敌人都可以挂载此组件复用移动逻辑。
/// 用法：挂载到与 PlayerAnimationController 同级的 GameObject 上，由上层（PlayerController / EnemyController）每帧调用 Tick()。
/// </summary>
public class CharacterMovement : MonoBehaviour
{
    [Header("移动速度")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float runMultiplier = 1.5f;
    [SerializeField] private float aimSpeedMultiplier = 0.5f;

    [Header("跳跃 & 重力")]
    [SerializeField] private float jumpHeight = 1.5f;
    [SerializeField] private float gravity = -9.81f;

    [Header("下蹲")]
    [SerializeField] private float standHeight = 2.0f;
    [SerializeField] private float crouchHeight = 1.2f;

    // 组件引用
    private CharacterController cc;
    private PlayerAnimationController animationController;

    // 运行时状态
    private float verticalVelocity;

    // 公开状态（外部只读）
    public bool IsGrounded { get; private set; }
    public bool IsCrouching { get; private set; }

    void Start()
    {
        cc = GetComponentInParent<CharacterController>();
        animationController = GetComponentInChildren<PlayerAnimationController>();
    }

    /// <summary>
    /// 每帧由上层控制器调用，处理地面检测、重力、移动、动画驱动。
    /// </summary>
    /// <param name="moveInput">本地空间移动输入（x=左右, y=前后）</param>
    /// <param name="wantsToRun">是否想奔跑（上层已做完武器/瞄准拦截）</param>
    /// <param name="isAiming">是否正在瞄准（影响速度和奔跑）</param>
    public void Tick(Vector2 moveInput, bool wantsToRun, bool isAiming)
    {
        if (cc == null) return;

        // ── 地面检测 & 落地 ──
        bool wasGrounded = IsGrounded;
        IsGrounded = cc.isGrounded;
        if (!wasGrounded && IsGrounded)
            animationController?.PlayLand();

        // ── 重力 ──
        if (IsGrounded && verticalVelocity < 0)
        {
            verticalVelocity = -2f; // 微小下压力，防止斜坡悬空
        }
        else
        {
            verticalVelocity += gravity * Time.deltaTime;
        }

        // ── 水平移动 ──
        Vector3 moveDir = transform.right * moveInput.x + transform.forward * moveInput.y;

        bool actualRunning = wantsToRun && moveInput.magnitude > 0.1f;
        float speed = walkSpeed;
        if (actualRunning && !isAiming)
        {
            speed = walkSpeed * runMultiplier;
        }
        else if (isAiming)
        {
            speed = walkSpeed * aimSpeedMultiplier;
            actualRunning = false;
        }

        Vector3 finalVelocity = moveDir * speed;
        finalVelocity.y = verticalVelocity;
        cc.Move(finalVelocity * Time.deltaTime);

        // ── 动画驱动 ──
        animationController?.ApplyLocomotion(moveInput, actualRunning);
    }

    /// <summary>
    /// 触发跳跃。只有在地面上时才生效。
    /// </summary>
    public void Jump()
    {
        if (!IsGrounded) return;
        verticalVelocity = Mathf.Sqrt(jumpHeight * -2f * gravity);
    }

    /// <summary>
    /// 切换下蹲状态，自动调整 CharacterController 高度/中心并驱动动画。
    /// </summary>
    public void ToggleCrouch()
    {
        IsCrouching = !IsCrouching;

        float h = IsCrouching ? crouchHeight : standHeight;
        cc.height = h;
        cc.center = new Vector3(0, h / 2f, 0);

        animationController?.ApplyCrouch(IsCrouching);
    }
}
