using System.Collections;
using UnityEngine;

/// <summary>
/// 敌人射击组件：读取 WeaponData (ScriptableObject) 获取武器参数，
/// 从 TP 枪模型的 SOCKET_Muzzle 朝目标发射射线。
/// 管理弹药、换弹、射击间隔、散布、朝向检测。
/// 挂在 Enemy 对象上，由 EnemyController 每帧调用 Tick()。
/// </summary>
public class EnemyShooting : MonoBehaviour
{
    [Header("武器数据")]
    [SerializeField] private WeaponData weaponData;

    [Header("射击节奏")]
    [SerializeField] private float fireRate = 0.3f;          // 射速（SO 里没有，自己维护）
    [SerializeField] private float reloadDuration = 2.0f;    // 换弹时长（秒）

    [Header("目标")]
    [SerializeField] private Transform target;

    [Header("朝向检测")]
    [SerializeField] private float faceThreshold = 15f;

    [Header("Debug")]
    [SerializeField] private bool showDebugRay = true;

    // 组件引用
    private PlayerAnimationController animController;
    private float fireTimer;

    // 运行时弹药
    private int currentAmmoInClip;
    private bool isReloading;

    /// <summary>由 EnemyController 在感知到目标后设置</summary>
    public Transform Target { get => target; set => target = value; }

    /// <summary>当前是否在换弹中（外部只读）</summary>
    public bool IsReloading => isReloading;

    void Start()
    {
        animController = GetComponentInChildren<PlayerAnimationController>();

        // 初始化弹药
        if (weaponData != null)
            currentAmmoInClip = weaponData.maxAmmoInClip;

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
    /// 每帧由 EnemyController 调用。
    /// </summary>
    public void Tick()
    {
        if (target == null) return;
        if (animController == null) return;
        if (isReloading) return;

        fireTimer -= Time.deltaTime;
        if (fireTimer > 0f) return;

        if (!IsFacingTarget()) return;

        // 弹夹空了 → 触发换弹
        if (currentAmmoInClip <= 0)
        {
            StartCoroutine(ReloadRoutine());
            return;
        }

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
        if (weaponData == null) return;

        Transform activeModel = animController.ActiveTPModel;
        if (activeModel == null) return;

        Transform muzzle = FindDeepChild(activeModel, "SOCKET_Muzzle");
        if (muzzle == null)
        {
            Debug.LogWarning($"[EnemyShooting] {name} TP 枪模型 {activeModel.name} 中找不到 SOCKET_Muzzle");
            return;
        }

        currentAmmoInClip--;

        // 播放 TP 身体开火动画 + 枪机械动画
        animController.PlayTPFireAnim();
        animController.TPGunAnimController?.PlayShoot();

        // 发布 Shooted 事件 → GunEffectManager 播枪口火焰、PlayerSoundManager 播枪声
        GameEventBus.GetInstance().Publish(GameEventType.OnShooted,
            new Shooted(muzzle.position, Quaternion.LookRotation(-muzzle.up),
                weaponData.fireSoundPath, activeModel.gameObject.layer));

        // 计算射击方向：以枪口朝向为基准（和玩家 GunBase 一致：-muzzle.up = 枪管前向），加散布
        Vector3 baseForward = -muzzle.up;
        Vector3 rightAxis = muzzle.right;
        Vector3 upAxis = muzzle.forward;

        Vector3 fireDir = baseForward;
        if (weaponData.spreadAngle > 0f)
        {
            Vector2 randomPoint = Random.insideUnitCircle;
            fireDir += rightAxis * randomPoint.x * weaponData.spreadAngle;
            fireDir += upAxis * randomPoint.y * weaponData.spreadAngle;
            fireDir.Normalize();
        }

        // 射线检测
        if (Physics.Raycast(muzzle.position, fireDir, out RaycastHit hit, weaponData.fireRange, weaponData.hitLayers))
        {
            if (showDebugRay)
                Debug.DrawLine(muzzle.position, hit.point, Color.green, 0.5f);

            GameEventBus.GetInstance().Publish(GameEventType.OnBulletHit,
                new BulletHitEventData(hit, weaponData.weaponDamage, null));
        }
        else
        {
            if (showDebugRay)
                Debug.DrawRay(muzzle.position, fireDir * weaponData.fireRange, Color.red, 0.5f);
        }
    }

    private IEnumerator ReloadRoutine()
    {
        if (weaponData == null) yield break;

        isReloading = true;
        bool isEmpty = currentAmmoInClip <= 0;

        // 播放 TP 身体换弹动画 + 枪机械动画
        animController.PlayTPReloadAnim(isEmpty);

        yield return new WaitForSeconds(reloadDuration);

        // 备弹无限 → 直接填满
        currentAmmoInClip = weaponData.maxAmmoInClip;
        isReloading = false;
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
