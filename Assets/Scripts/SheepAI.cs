using System.Collections;
using UnityEngine;
using UnityEngine.AI;

/// <summary>
/// Oveja controlada mediante una máquina de estados finitos (FSM).
/// Cada estado es una corrutina; ChangeState() detiene la del estado
/// anterior y arranca la del nuevo. Una corrutina "sensor" independiente
/// (DetectionRoutine) vigila al jugador y dispara la transición a Scared.
///
/// Estados:
///   Grazing     -> sentada pastando (fuera del corral)
///   Roaming     -> paseando hacia un punto aleatorio (fuera del corral)
///   Scared      -> huyendo del perro
///   PenGrazing  -> pastando dentro del corral
///   PenRoaming  -> paseando dentro del corral
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
public class SheepAI : MonoBehaviour
{
    public enum SheepState
    {
        Grazing,
        Roaming,
        Scared,
        PenGrazing,
        PenRoaming
    }

    [Header("Player Detection")]
    [SerializeField] private float detectionRadius = 5f;
    [SerializeField] private float escapeRadius = 7f;
    [SerializeField] private float detectionCheckInterval = 0.15f;

    [Header("Roaming")]
    [SerializeField] private float roamingRadius = 6f;
    [SerializeField] private float sampleDistance = 3f;
    [SerializeField] private float maxRoamingTime = 12f;
    [SerializeField] private float arrivalTolerance = 0.2f;
    [SerializeField] private float retryDelay = 1f;

    [Header("Grazing Time")]
    [SerializeField] private float minGrazingTime = 2f;
    [SerializeField] private float maxGrazingTime = 5f;

    [Header("Movement")]
    [SerializeField] private float normalSpeed = 2f;
    [SerializeField] private float scaredSpeed = 4f;

    [Header("Flee")]
    [SerializeField] private float fleeDistance = 8f;
    [SerializeField] private float fleeUpdateInterval = 0.5f;

    [Header("Animations")]
    [SerializeField] private Animator sheepAnimator;

    [SerializeField] private string walkAnimation = "walk_forward";
    [SerializeField] private string runAnimation = "run_forward";
    [SerializeField] private string sitDownAnimation = "stand_to_sit";
    [SerializeField] private string standUpAnimation = "sit_to_stand";

    [Tooltip("Segundos que dura la animación de levantarse antes de caminar. 0 = no esperar.")]
    [SerializeField] private float standUpDuration = 0.6f;

    [Header("Debug")]
    [SerializeField] private bool logStateChanges = false;

    private NavMeshAgent agent;
    private Transform player;
    private SheepPen currentPen;

    private SheepState currentState;
    private Coroutine stateRoutine;
    private WaitUntil waitForNavMesh;

    private string currentAnimation = "";

    public SheepState CurrentState => currentState;

    private void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        waitForNavMesh = new WaitUntil(() => agent.isOnNavMesh);

        if (sheepAnimator == null)
            sheepAnimator = GetComponentInChildren<Animator>();

        if (sheepAnimator != null)
        {
            sheepAnimator.applyRootMotion = false;
        }
        else
        {
            Debug.LogWarning("No se ha encontrado el Animator de la oveja.", this);
        }
    }

    private void Start()
    {
        GameObject playerObject = GameObject.FindGameObjectWithTag("Player");

        if (playerObject != null)
            player = playerObject.transform;
        else
            Debug.LogWarning("No se ha encontrado ningún objeto con el Tag Player.", this);

        agent.speed = normalSpeed;

        if (!IsInsidePen())
            ChangeState(SheepState.Grazing);

        StartCoroutine(DetectionRoutine());
    }

    private bool IsInsidePen()
    {
        return currentState == SheepState.PenGrazing ||
               currentState == SheepState.PenRoaming;
    }

    private void ChangeState(SheepState newState)
    {
        if (stateRoutine != null)
            StopCoroutine(stateRoutine);

        if (logStateChanges)
            Debug.Log(name + ": " + currentState + " -> " + newState, this);

        currentState = newState;

        switch (newState)
        {
            case SheepState.Grazing:
            case SheepState.PenGrazing:
                stateRoutine = StartCoroutine(GrazingRoutine());
                break;

            case SheepState.Roaming:
            case SheepState.PenRoaming:
                stateRoutine = StartCoroutine(RoamingRoutine());
                break;

            case SheepState.Scared:
                stateRoutine = StartCoroutine(ScaredRoutine());
                break;
        }
    }
    private IEnumerator GrazingRoutine()
    {
        yield return waitForNavMesh;

        agent.speed = normalSpeed;
        agent.isStopped = true;
        agent.ResetPath();

        PlayAnimation(sitDownAnimation);

        yield return new WaitForSeconds(
            Random.Range(minGrazingTime, maxGrazingTime)
        );

        ChangeState(IsInsidePen()
            ? SheepState.PenRoaming
            : SheepState.Roaming);
    }
    private IEnumerator RoamingRoutine()
    {
        yield return waitForNavMesh;

        bool insidePen = IsInsidePen();

        agent.speed = normalSpeed;
        agent.isStopped = true;

        if (standUpDuration > 0f && PlayAnimation(standUpAnimation))
            yield return new WaitForSeconds(standUpDuration);

        agent.isStopped = false;

        while (!ChooseRoamingDestination(insidePen))
            yield return new WaitForSeconds(retryDelay);

        PlayAnimation(walkAnimation);

        float timeout = Time.time + maxRoamingTime;

        while (Time.time < timeout &&
               (agent.pathPending ||
                agent.remainingDistance > agent.stoppingDistance + arrivalTolerance))
        {
            yield return null;
        }

        ChangeState(insidePen
            ? SheepState.PenGrazing
            : SheepState.Grazing);
    }

    private IEnumerator ScaredRoutine()
    {
        yield return waitForNavMesh;

        agent.speed = scaredSpeed;
        agent.isStopped = false;

        PlayAnimation(runAnimation);

        while (player != null &&
               Vector3.Distance(transform.position, player.position) <= escapeRadius)
        {
            FleeFromPlayer();
            yield return new WaitForSeconds(fleeUpdateInterval);
        }

        ChangeState(SheepState.Grazing);
    }

    private IEnumerator DetectionRoutine()
    {
        WaitForSeconds wait = new WaitForSeconds(detectionCheckInterval);

        while (!IsInsidePen())
        {
            if (player != null &&
                currentState != SheepState.Scared &&
                Vector3.Distance(transform.position, player.position) <= detectionRadius)
            {
                ChangeState(SheepState.Scared);
            }

            yield return wait;
        }
    }

    private bool ChooseRoamingDestination(bool insidePen)
    {
        if (insidePen)
        {
            if (currentPen == null)
                return false;

            return currentPen.TryGetRandomNavMeshPoint(
                out Vector3 penDestination
            ) && agent.SetDestination(penDestination);
        }

        for (int i = 0; i < 10; i++)
        {
            Vector3 randomDirection =
                Random.insideUnitSphere * roamingRadius;

            randomDirection.y = 0f;

            Vector3 targetPosition =
                transform.position + randomDirection;

            NavMeshHit hit;

            if (NavMesh.SamplePosition(
                targetPosition,
                out hit,
                sampleDistance,
                NavMesh.AllAreas))
            {
                if (agent.SetDestination(hit.position))
                    return true;
            }
        }

        return false;
    }

    private void FleeFromPlayer()
    {
        if (player == null)
            return;

        Vector3 direction =
            transform.position - player.position;

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.01f)
        {
            direction = Random.insideUnitSphere;
            direction.y = 0f;
        }

        direction.Normalize();

        Vector3 targetPosition =
            transform.position + direction * fleeDistance;

        NavMeshHit hit;

        if (NavMesh.SamplePosition(
            targetPosition,
            out hit,
            sampleDistance,
            NavMesh.AllAreas))
        {
            agent.SetDestination(hit.position);
        }
    }

    private bool PlayAnimation(string animationName)
    {
        if (sheepAnimator == null ||
            string.IsNullOrEmpty(animationName))
            return false;

        if (currentAnimation == animationName)
            return false;

        int stateHash = Animator.StringToHash(animationName);

        if (!sheepAnimator.HasState(0, stateHash))
        {
            Debug.LogWarning(
                "No existe el estado de animación '" +
                animationName + "' en el Animator de " + gameObject.name,
                this
            );

            return false;
        }

        sheepAnimator.CrossFadeInFixedTime(
            stateHash,
            0.15f
        );

        currentAnimation = animationName;

        return true;
    }
    public bool EnterPen(SheepPen pen)
    {
        if (IsInsidePen())
            return false;

        currentPen = pen;

        ChangeState(SheepState.PenGrazing);

        return true;
    }
}