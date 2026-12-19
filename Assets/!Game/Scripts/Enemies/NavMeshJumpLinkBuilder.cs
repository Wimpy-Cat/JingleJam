using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

public class NavMeshJumpLinkBuilder : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private NavMeshSurface _navMeshSurface;

    [Header("Detection")]
    [SerializeField] private LayerMask _surfaceMask = ~0;
    [SerializeField] private float _minJumpHeight = 0.45f;
    [SerializeField] private float _maxJumpHeight = 2.0f;
    [SerializeField] private float _topInset = 0.7f;
    [SerializeField] private float _outerOffset = 0.8f;
    [SerializeField] private float _edgeMargin = 0.45f;
    [SerializeField] private float _navSampleRadius = 1.0f;

    [Header("Link Cost")]
    [SerializeField] private float _jumpCostModifier = 1.15f;
    [SerializeField] private int _area = 0;

    private readonly List<NavMeshLinkInstance> _links = new List<NavMeshLinkInstance>();
    private readonly Collider[] _colliderBuffer = new Collider[128];

    private void OnEnable()
    {
        RebuildLinks();
    }

    private void OnDisable()
    {
        ClearLinks();
    }

    [ContextMenu("Rebuild Links")]
    public void RebuildLinks()
    {
        ClearLinks();

        NavMeshData data = _navMeshSurface.navMeshData;
        if (data == null)
        {
            return;
        }

        Bounds sourceBounds = data.sourceBounds;
        Vector3 worldCenter = _navMeshSurface.transform.TransformPoint(sourceBounds.center);

        int count = Physics.OverlapBoxNonAlloc(
            worldCenter,
            sourceBounds.extents,
            _colliderBuffer,
            _navMeshSurface.transform.rotation,
            _surfaceMask,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < count; i++)
        {
            BoxCollider box = _colliderBuffer[i] as BoxCollider;
            if (box == null)
            {
                continue;
            }

            TryBuildBoxLinks(box);
        }
    }

    public void ClearLinks()
    {
        for (int i = 0; i < _links.Count; i++)
        {
            NavMesh.RemoveLink(_links[i]);
        }

        _links.Clear();
    }

    private void TryBuildBoxLinks(BoxCollider box)
    {
        Vector3 worldScale = box.transform.lossyScale;
        float halfX = Mathf.Abs(box.size.x * worldScale.x) * 0.5f;
        float halfY = Mathf.Abs(box.size.y * worldScale.y) * 0.5f;
        float halfZ = Mathf.Abs(box.size.z * worldScale.z) * 0.5f;

        if (halfX < 0.4f || halfZ < 0.4f)
        {
            return;
        }

        Vector3 center = box.transform.TransformPoint(box.center);
        Vector3 up = box.transform.up;
        if (up.y < 0.85f)
        {
            return;
        }

        float topY = center.y + halfY;
        Vector3 right = box.transform.right;
        Vector3 forward = box.transform.forward;

        TryCreateEdgeLink(center, topY, forward, halfZ, halfX * 2f);
        TryCreateEdgeLink(center, topY, -forward, halfZ, halfX * 2f);
        TryCreateEdgeLink(center, topY, right, halfX, halfZ * 2f);
        TryCreateEdgeLink(center, topY, -right, halfX, halfZ * 2f);
    }

    private void TryCreateEdgeLink(Vector3 center, float topY, Vector3 outDir, float halfDepth, float edgeLength)
    {
        Vector3 flatOut = new Vector3(outDir.x, 0f, outDir.z);
        if (flatOut.sqrMagnitude < 0.01f)
        {
            return;
        }

        flatOut.Normalize();
        Vector3 edgeCenter = new Vector3(center.x, topY, center.z) + flatOut * halfDepth;

        Vector3 topProbe = edgeCenter - flatOut * _topInset;
        if (!NavMesh.SamplePosition(topProbe, out NavMeshHit topHit, _navSampleRadius, NavMesh.AllAreas))
        {
            return;
        }

        if (Mathf.Abs(topHit.position.y - topY) > 0.55f)
        {
            return;
        }

        Vector3 outerRayOrigin = edgeCenter + flatOut * _outerOffset + Vector3.up * 0.5f;
        if (!Physics.Raycast(outerRayOrigin, Vector3.down, out RaycastHit groundHit, _maxJumpHeight + 1.5f, _surfaceMask, QueryTriggerInteraction.Ignore))
        {
            return;
        }

        float drop = topHit.position.y - groundHit.point.y;
        if (drop < _minJumpHeight || drop > _maxJumpHeight)
        {
            return;
        }

        if (!NavMesh.SamplePosition(groundHit.point, out NavMeshHit botHit, _navSampleRadius, NavMesh.AllAreas))
        {
            return;
        }

        if (Mathf.Abs(botHit.position.y - groundHit.point.y) > 0.55f)
        {
            return;
        }

        Vector3 clearanceStart = new Vector3(topHit.position.x, topHit.position.y + 0.4f, topHit.position.z);
        Vector3 clearanceEnd = new Vector3(botHit.position.x, topHit.position.y + 0.4f, botHit.position.z);
        if (Physics.Linecast(clearanceStart, clearanceEnd, _surfaceMask, QueryTriggerInteraction.Ignore))
        {
            return;
        }

        Vector3 midPoint = (topHit.position + botHit.position) * 0.5f;
        Quaternion linkRotation = Quaternion.LookRotation(flatOut, Vector3.up);
        Quaternion invRotation = Quaternion.Inverse(linkRotation);

        NavMeshLinkData linkData = new NavMeshLinkData
        {
            startPosition = invRotation * (topHit.position - midPoint),
            endPosition = invRotation * (botHit.position - midPoint),
            width = Mathf.Max(0.2f, edgeLength - _edgeMargin * 2f),
            costModifier = _jumpCostModifier,
            bidirectional = true,
            area = _area,
            agentTypeID = _navMeshSurface.agentTypeID
        };

        NavMeshLinkInstance instance = NavMesh.AddLink(linkData, midPoint, linkRotation);
        if (NavMesh.IsLinkValid(instance))
        {
            _links.Add(instance);
        }
    }
}
