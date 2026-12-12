using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// 简单敌人控制器（测试阶段）：鼠标左键点击地面，敌人通过 NavMeshAgent 移动到目标点。
/// 动画通过 PlayerAnimationController 驱动。
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class EnemyController : MonoBehaviour
{
    [Header("动画")]
    [SerializeField] private PlayerAnimationController animationController;

    [Header("战斗")]
    [SerializeField] private EnemyShooting shooting;

    private NavMeshAgent agent;
    private Camera mainCam;

    void Start()
    {
        agent = GetComponent<NavMeshAgent>();
        mainCam = Camera.main;

        // 如果 Enemy 初始位置不在 NavMesh 上，就近吸附
        if (!agent.isOnNavMesh)
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit navHit, 10f, NavMesh.AllAreas))
            {
                agent.Warp(navHit.position);
            }
            else
            {
                Debug.LogError($"Enemy {name} 附近 10m 内没找到 NavMesh，请确认场景已 Bake 且 Enemy 离地面不算太远。");
            }
        }

        if (animationController == null)
            animationController = GetComponentInChildren<PlayerAnimationController>();

        if (shooting == null)
            shooting = GetComponent<EnemyShooting>();
    }

    void Update()
    {
        HandleClickToMove();
        shooting?.Tick();
        DriveAnimation();
    }

    /// <summary>
    /// 鼠标左键点击 → 射线检测地面 → 设置 NavMeshAgent 目标点
    /// </summary>
    private void HandleClickToMove()
    {
      
        if (!Input.GetMouseButtonDown(0)) return;

        

        Ray ray = mainCam.ScreenPointToRay(Input.mousePosition);
        if (Physics.Raycast(ray, out RaycastHit hit, 200f))
        {
            bool success = agent.SetDestination(hit.point);
            Debug.Log($"点击位置: {hit.point}, SetDestination 结果: {success}, pathStatus: {agent.pathStatus}, hasPath: {agent.hasPath}");
        }
    }

    /// <summary>
    /// 把 NavMeshAgent 的速度转为本地空间移动输入，驱动动画
    /// </summary>
    private void DriveAnimation()
    {
        if (animationController == null) return;

        // agent.velocity 是世界空间速度，转为本地空间给动画用
        Vector3 localVel = transform.InverseTransformDirection(agent.velocity);
        // 归一化到 [0,1] 范围（除以 agent.speed）
        float speed = agent.speed > 0.01f ? agent.speed : 5f;
        Vector2 moveInput = new Vector2(localVel.x / speed, localVel.z / speed);
        bool isRunning = agent.velocity.magnitude > 1f;

        animationController.ApplyLocomotion(moveInput, isRunning);
    }
}
