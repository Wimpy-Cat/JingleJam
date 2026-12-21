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
    [SerializeField] private float _maxJumpHeight = 5.8f;
    [SerializeField] private float _maxDropDownHeight = 10.0f;
    [SerializeField] private float _topInset = 0.7f;
    [SerializeField] private float _outerOffset = 1.0f;
    [SerializeField] private float _edgeMargin = 0.45f;
    [SerializeField] private float _edgeSampleStep = 1.5f;
    [SerializeField] private float _navSampleRadius = 1.35f;
    [SerializeField] private float _maxNavYOffset = 1.15f;

    [Header("Link Cost")]
    [SerializeField] private float _jumpCostModifier = 1.15f;
    [SerializeField] private int _area = 0;

    private readonly List<NavMeshLinkInstance> _links = new List<NavMeshLinkInstance>();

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
        Bounds worldBounds = new Bounds(worldCenter, sourceBounds.size);

        BoxCollider[] boxes = FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude);
        for (int i = 0; i < boxes.Length; i++)
        {
            BoxCollider box = boxes[i];
            if (box.isTrigger || ((1 << box.gameObject.layer) & _surfaceMask) == 0)
            {
                continue;
            }

            if (!worldBounds.Intersects(box.bounds))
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
        Vector3 halfExtents = new Vector3(
            Mathf.Abs(box.size.x * worldScale.x) * 0.5f,
            Mathf.Abs(box.size.y * worldScale.y) * 0.5f,
            Mathf.Abs(box.size.z * worldScale.z) * 0.5f);

        Vector3[] axes = { box.transform.right, box.transform.up, box.transform.forward };
        float[] extents = { halfExtents.x, halfExtents.y, halfExtents.z };

        int upIndex = -1;
        float bestUpDot = 0.85f;
        for (int i = 0; i < 3; i++)
        {
            float absY = Mathf.Abs(axes[i].y);
            if (absY >= bestUpDot)
            {
                bestUpDot = absY;
                upIndex = i;
            }
        }

        if (upIndex < 0)
        {
            return;
        }

        int axisA = (upIndex + 1) % 3;
        int axisB = (upIndex + 2) % 3;
        float halfA = extents[axisA];
        float halfB = extents[axisB];
        if (halfA < 0.4f || halfB < 0.4f)
        {
            return;
        }

        Vector3 center = box.transform.TransformPoint(box.center);
        float topY = center.y + extents[upIndex];
        Vector3 dirA = axes[axisA];
        Vector3 dirB = axes[axisB];

        TryCreateEdgeLinks(center, topY, dirA, dirB, halfA, halfB * 2f);
        TryCreateEdgeLinks(center, topY, -dirA, dirB, halfA, halfB * 2f);
        TryCreateEdgeLinks(center, topY, dirB, dirA, halfB, halfA * 2f);
        TryCreateEdgeLinks(center, topY, -dirB, dirA, halfB, halfA * 2f);
    }

    private void TryCreateEdgeLinks(
        Vector3 center,
        float topY,
        Vector3 outDir,
        Vector3 tangentDir,
        float halfDepth,
        float edgeLength)
    {
        Vector3 flatOut = new Vector3(outDir.x, 0f, outDir.z);
        Vector3 flatTangent = new Vector3(tangentDir.x, 0f, tangentDir.z);
        if (flatOut.sqrMagnitude < 0.01f || flatTangent.sqrMagnitude < 0.01f)
        {
            return;
        }

        flatOut.Normalize();
        flatTangent.Normalize();

        float usableLength = Mathf.Max(0.2f, edgeLength - _edgeMargin * 2f);
        int segments = Mathf.Max(1, Mathf.RoundToInt(usableLength / Mathf.Max(0.5f, _edgeSampleStep)));
        float segmentWidth = usableLength / segments;

        for (int i = 0; i < segments; i++)
        {
            float offset = segments == 1 ? 0f : -usableLength * 0.5f + segmentWidth * (i + 0.5f);
            Vector3 edgePoint = new Vector3(center.x, topY, center.z) + flatOut * halfDepth + flatTangent * offset;
            TryCreateSingleLink(edgePoint, topY, flatOut, segmentWidth);
        }
    }

    private void TryCreateSingleLink(Vector3 edgePoint, float topY, Vector3 flatOut, float linkWidth)
    {
        Vector3 topProbe = edgePoint - flatOut * _topInset;
        if (!NavMesh.SamplePosition(topProbe, out NavMeshHit topHit, _navSampleRadius, NavMesh.AllAreas))
        {
            return;
        }

        if (Mathf.Abs(topHit.position.y - topY) > _maxNavYOffset)
        {
            return;
        }

        Vector3 outerRayOrigin = edgePoint + flatOut * _outerOffset + Vector3.up * 0.5f;
        if (!Physics.Raycast(outerRayOrigin, Vector3.down, out RaycastHit groundHit, _maxDropDownHeight + 2f, _surfaceMask, QueryTriggerInteraction.Ignore))
        {
            return;
        }

        float surfaceDrop = topY - groundHit.point.y;
        if (surfaceDrop < _minJumpHeight || surfaceDrop > _maxDropDownHeight)
        {
            return;
        }

        if (!NavMesh.SamplePosition(groundHit.point, out NavMeshHit botHit, _navSampleRadius, NavMesh.AllAreas))
        {
            return;
        }

        if (Mathf.Abs(botHit.position.y - groundHit.point.y) > _maxNavYOffset)
        {
            return;
        }

        float navDrop = topHit.position.y - botHit.position.y;
        if (navDrop < _minJumpHeight || navDrop > _maxDropDownHeight)
        {
            return;
        }

        Vector3 clearanceStart = new Vector3(topHit.position.x, topHit.position.y + 0.5f, topHit.position.z);
        Vector3 clearanceEnd = new Vector3(botHit.position.x, topHit.position.y + 0.5f, botHit.position.z);
        if (Physics.Linecast(clearanceStart, clearanceEnd, _surfaceMask, QueryTriggerInteraction.Ignore))
        {
            return;
        }

        bool bidirectional = navDrop <= _maxJumpHeight && surfaceDrop <= _maxJumpHeight;
        Vector3 midPoint = (topHit.position + botHit.position) * 0.5f;
        Quaternion linkRotation = Quaternion.LookRotation(flatOut, Vector3.up);
        Quaternion invRotation = Quaternion.Inverse(linkRotation);

        NavMeshLinkData linkData = new NavMeshLinkData
        {
            startPosition = invRotation * (topHit.position - midPoint),
            endPosition = invRotation * (botHit.position - midPoint),
            width = linkWidth,
            costModifier = _jumpCostModifier,
            bidirectional = bidirectional,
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
