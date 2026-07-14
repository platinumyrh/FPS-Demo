using UnityEngine;

/// <summary>
/// 敌人射击组件：从 TP 枪模型的 SOCKET_Muzzle 位置朝目标发射射线。
/// 包含射击间隔、散布、朝向检测。挂在 Enemy 对象上，由 EnemyController 每帧调用 Tick()。
/// </summary>
public class EnemyShooting : MonoBehaviour
{
    [Header("目标")]
    [SerializeField] private Transform target;

    [Header("射击参数")]
    [SerializeField] private float fireRate = 0.3f;
    [SerializeField] private float damage = 15f;
    [SerializeField] private float range = 100f;
    [SerializeField] private float spreadAngle = 0.03f;
    [SerializeField] private LayerMask hitLayers = 1 << 0;

    [Header("朝向检测")]
    [SerializeField] private float faceThreshold = 15f; // 与目标方向偏差小于这个角度才允许开枪

    [Header("Debug")]
    [SerializeField] private bool showDebugRay = true;

    // 组件引用
    private PlayerAnimationController animController;
    private float fireTimer;

    /// <summary>由 EnemyController 在感知到目标后设置</summary>
    public Transform Target { get => target; set => target = value; }

    /// <summary>当前是否可以开火（朝向正确 + 冷却完毕）</summary>
    public bool CanFire => target != null && fireTimer <= 0f && IsFacingTarget();

    void Start()
    {
        animController = GetComponentInChildren<PlayerAnimationController>();

        // 如果还没有激活的武器，默认装备第一把
        if (animController != null && animController.ActiveTPModel == null)
            animController.EquipDefaultWeapon();

        // 自动找玩家
        if (target == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) target = player.transform;
        }
    }

    /// <summary>
    /// 每帧由 EnemyController 调用。管理射击计时器，冷却完毕且朝向正确时开火。
    /// </summary>
    public void Tick()
    {
        if (target == null) return;
        if (animController == null) return;

        fireTimer -= Time.deltaTime;
        if (fireTimer > 0f) return;

        if (!IsFacingTarget()) return;

        Fire();
        fireTimer = fireRate;
    }

    private bool IsFacingTarget()
    {
        Vector3 dirToTarget = (target.position - transform.position).normalized;
        dirToTarget.y = 0;
        float angle = Vector3.Angle(transform.forward, dirToTarget);
        return angle < faceThreshold;
    }

    private void Fire()
    {
        Transform activeModel = animController.ActiveTPModel;
        if (activeModel == null) return;

        Transform muzzle = FindDeepChild(activeModel, "SOCKET_Muzzle");
        if (muzzle == null)
        {
            Debug.LogWarning($"[EnemyShooting] {name} 的 TP 枪模型 {activeModel.name} 中找不到 SOCKET_Muzzle");
            return;
        }

        // 播放 TP 身体开火动画 + 枪机械动画
        animController.PlayTPFireAnim();
        animController.TPGunAnimController?.PlayShoot();

        // 发布 Shooted 事件 → GunEffectManager 播放枪口火焰、PlayerSoundManager 播放枪声
        GameEventBus.GetInstance().Publish(GameEventType.OnShooted,
            new Shooted(muzzle.position, Quaternion.LookRotation(-muzzle.up), null, activeModel.gameObject.layer));

        // 计算射击方向：朝目标 + 散布
        Vector3 dirToTarget = (target.position - muzzle.position).normalized;
        Vector3 spread = Random.insideUnitSphere * spreadAngle;
        Vector3 fireDir = (dirToTarget + spread).normalized;

        // 射线检测
        if (Physics.Raycast(muzzle.position, fireDir, out RaycastHit hit, range, hitLayers))
        {
            if (showDebugRay)
                Debug.DrawLine(muzzle.position, hit.point, Color.green, 0.5f);

            GameEventBus.GetInstance().Publish(GameEventType.OnBulletHit,
                new BulletHitEventData(hit, damage, null));
        }
        else
        {
            if (showDebugRay)
                Debug.DrawRay(muzzle.position, fireDir * range, Color.red, 0.5f);
        }
    }

    private Transform FindDeepChild(Transform parent, string targetName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == targetName) return child;
            Transform result = FindDeepChild(child, targetName);
            if (result != null) return result;
        }
        return null;
    }
}
