
using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(BoxCollider))]
public class SheepPen : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameManager gameManager;

    [Header("Roaming")]
    [SerializeField] private float borderMargin = 0.7f;

    private BoxCollider penCollider;

    private void Awake()
    {
        penCollider = GetComponent<BoxCollider>();
    }

    private void OnTriggerEnter(Collider other)
    {
        TryRescueSheep(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryRescueSheep(other);
    }

    private void TryRescueSheep(Collider other)
    {
        SheepAI sheep = other.GetComponentInParent<SheepAI>();

        if (sheep == null)
            return;

        if (gameManager == null)
        {
            Debug.LogError(
                "SheepPen: No hay un GameManager asignado en el Inspector.",
                this
            );
            return;
        }

        if (sheep.EnterPen(this))
        {
            gameManager.RegisterSheepRescued();

            Debug.Log(
                "¡Oveja rescatada! " + sheep.name,
                sheep
            );
        }
    }

    public bool TryGetRandomNavMeshPoint(out Vector3 result)
    {
        result = Vector3.zero;

        Vector3 localCenter = penCollider.center;
        Vector3 halfSize = penCollider.size * 0.5f;

        float minX = -halfSize.x + borderMargin;
        float maxX = halfSize.x - borderMargin;
        float minZ = -halfSize.z + borderMargin;
        float maxZ = halfSize.z - borderMargin;

        if (minX >= maxX || minZ >= maxZ)
            return false;

        for (int i = 0; i < 15; i++)
        {
            Vector3 localPoint = new Vector3(
                localCenter.x + Random.Range(minX, maxX),
                localCenter.y,
                localCenter.z + Random.Range(minZ, maxZ)
            );

            Vector3 worldPoint =
                penCollider.transform.TransformPoint(localPoint);

            NavMeshHit hit;

            if (NavMesh.SamplePosition(
                worldPoint,
                out hit,
                2f,
                NavMesh.AllAreas))
            {
                Vector3 checkPoint =
                    penCollider.transform.InverseTransformPoint(hit.position);

                if (Mathf.Abs(checkPoint.x - localCenter.x) <=
                        halfSize.x - borderMargin &&
                    Mathf.Abs(checkPoint.z - localCenter.z) <=
                        halfSize.z - borderMargin)
                {
                    result = hit.position;
                    return true;
                }
            }
        }

        return false;
    }
}
