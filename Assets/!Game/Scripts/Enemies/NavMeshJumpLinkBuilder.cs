using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

public class NavMeshJumpLinkBuilder : MonoBehaviour
{
    private const float QuantizeStep = 0.05f;
    private const float DedupeCellSize = 1.0f;

    [Header("References")]
    [SerializeField] private NavMeshSurface _navMeshSurface;

    [Header("Detection")]
    [SerializeField] private LayerMask _surfaceMask = 51;
    [SerializeField] private float _minEdgeLength = 0.45f;
    [SerializeField] private float _maxSegmentWidth = 3.5f;
    [SerializeField] private float _minJumpHeight = 0.45f;
    [SerializeField] private float _maxJumpHeight = 3.5f;
    [SerializeField] private float _topInset = 0.35f;
    [SerializeField] private float _minHorizontalReach = 0.85f;
    [SerializeField] private float _maxHorizontalReach = 2.9f;
    [SerializeField] private float _horizontalStep = 0.7f;
    [SerializeField] private float _verticalSampleStep = 1.1f;
    [SerializeField] private float _navSampleRadius = 1.0f;
    [SerializeField] private float _clearanceHeight = 0.45f;
    [SerializeField] private float _windowJumpReach = 3.2f;
    [SerializeField] private float _windowMinClearanceY = 1.85f;
    [SerializeField] private float _windowMaxClearanceY = 2.45f;
    [SerializeField] private float _minShortcutRatio = 2.2f;
    [SerializeField] private int _maxLinks = 1024;

    [Header("Link Cost")]
    [SerializeField] private float _jumpCostModifier = 1.0f;
    [SerializeField] private int _area = 0;

    private readonly List<NavMeshLinkInstance> _links = new List<NavMeshLinkInstance>();
    private readonly HashSet<CellPairKey> _placedPairs = new HashSet<CellPairKey>();
    private NavMeshPath _pathBuffer;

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

        if (_navMeshSurface.navMeshData == null)
        {
            return;
        }

        if (_pathBuffer == null)
        {
            _pathBuffer = new NavMeshPath();
        }

        NavMeshTriangulation triangulation = NavMesh.CalculateTriangulation();
        if (triangulation.indices.Length == 0)
        {
            return;
        }

        List<BoundaryEdge> boundaryEdges = ExtractBoundaryEdges(triangulation);
        for (int i = 0; i < boundaryEdges.Count; i++)
        {
            if (_links.Count >= _maxLinks)
            {
                break;
            }

            ProcessBoundaryEdge(boundaryEdges[i]);
        }
    }

    public void ClearLinks()
    {
        for (int i = 0; i < _links.Count; i++)
        {
            NavMesh.RemoveLink(_links[i]);
        }

        _links.Clear();
        _placedPairs.Clear();
    }

    private List<BoundaryEdge> ExtractBoundaryEdges(NavMeshTriangulation triangulation)
    {
        Vector3[] vertices = triangulation.vertices;
        int[] indices = triangulation.indices;
        Dictionary<EdgeKey, EdgeRecord> edgeMap = new Dictionary<EdgeKey, EdgeRecord>(indices.Length);

        for (int i = 0; i < indices.Length; i += 3)
        {
            Vector3 v0 = vertices[indices[i]];
            Vector3 v1 = vertices[indices[i + 1]];
            Vector3 v2 = vertices[indices[i + 2]];
            Vector3 centroid = (v0 + v1 + v2) / 3f;

            RegisterEdge(edgeMap, v0, v1, centroid);
            RegisterEdge(edgeMap, v1, v2, centroid);
            RegisterEdge(edgeMap, v2, v0, centroid);
        }

        List<BoundaryEdge> result = new List<BoundaryEdge>(edgeMap.Count / 4);
        foreach (KeyValuePair<EdgeKey, EdgeRecord> pair in edgeMap)
        {
            if (pair.Value.Count != 1)
            {
                continue;
            }

            EdgeRecord record = pair.Value;
            Vector3 edgeVec = record.End - record.Start;
            float length = new Vector2(edgeVec.x, edgeVec.z).magnitude;
            if (length < _minEdgeLength)
            {
                continue;
            }

            Vector3 flatDir = new Vector3(edgeVec.x, 0f, edgeVec.z).normalized;
            Vector3 outDir = new Vector3(-flatDir.z, 0f, flatDir.x);
            Vector3 mid = (record.Start + record.End) * 0.5f;
            Vector3 toEdge = mid - record.Centroid;
            toEdge.y = 0f;

            if (Vector3.Dot(outDir, toEdge) < 0f)
            {
                outDir = -outDir;
            }

            result.Add(new BoundaryEdge(record.Start, record.End, outDir, length));
        }

        return result;
    }

    private void RegisterEdge(Dictionary<EdgeKey, EdgeRecord> edgeMap, Vector3 a, Vector3 b, Vector3 centroid)
    {
        VertexKey ka = QuantizeVertex(a);
        VertexKey kb = QuantizeVertex(b);
        EdgeKey key = new EdgeKey(ka, kb);

        if (edgeMap.TryGetValue(key, out EdgeRecord existing))
        {
            existing.Count++;
            edgeMap[key] = existing;
            return;
        }

        edgeMap.Add(key, new EdgeRecord(a, b, centroid, 1));
    }

    private void ProcessBoundaryEdge(BoundaryEdge edge)
    {
        int segments = Mathf.Max(1, Mathf.CeilToInt(edge.Length / _maxSegmentWidth));
        float segmentWidth = Mathf.Max(0.25f, (edge.Length / segments) - 0.35f);

        for (int s = 0; s < segments; s++)
        {
            if (_links.Count >= _maxLinks)
            {
                return;
            }

            float t = (s + 0.5f) / segments;
            Vector3 segmentCenter = Vector3.Lerp(edge.Start, edge.End, t);
            Vector3 topProbe = segmentCenter - edge.OutDir * _topInset;

            if (!NavMesh.SamplePosition(topProbe, out NavMeshHit topHit, _navSampleRadius, NavMesh.AllAreas))
            {
                continue;
            }

            if (Mathf.Abs(topHit.position.y - segmentCenter.y) > 0.5f)
            {
                continue;
            }

            if (!TryFindLandingPoint(segmentCenter, topHit.position, edge.OutDir, out Vector3 botPos))
            {
                if (!TryFindWindowOrVaultPoint(segmentCenter, topHit.position, edge.OutDir, out botPos))
                {
                    continue;
                }
            }

            CellPairKey pairKey = new CellPairKey(QuantizeCell(topHit.position), QuantizeCell(botPos));
            if (!_placedPairs.Add(pairKey))
            {
                continue;
            }

            CreateLink(topHit.position, botPos, edge.OutDir, segmentWidth);
        }
    }

    private bool TryFindLandingPoint(Vector3 edgePoint, Vector3 topPos, Vector3 outDir, out Vector3 botPos)
    {
        botPos = Vector3.zero;
        float bestScore = float.MaxValue;
        bool found = false;

        for (float reach = _minHorizontalReach; reach <= _maxHorizontalReach + 0.01f; reach += _horizontalStep)
        {
            Vector3 xzProbe = edgePoint + outDir * reach;

            for (float dropTarget = _minJumpHeight + 0.4f; dropTarget <= _maxJumpHeight + 0.4f; dropTarget += _verticalSampleStep)
            {
                Vector3 sampleOrigin = new Vector3(xzProbe.x, topPos.y - dropTarget, xzProbe.z);
                if (!NavMesh.SamplePosition(sampleOrigin, out NavMeshHit botHit, _navSampleRadius, NavMesh.AllAreas))
                {
                    continue;
                }

                float actualDrop = topPos.y - botHit.position.y;
                if (actualDrop < _minJumpHeight || actualDrop > _maxJumpHeight)
                {
                    continue;
                }

                if (HasCeilingOrWallBlock(topPos, botHit.position))
                {
                    continue;
                }

                if (HasShortWalkablePath(topPos, botHit.position))
                {
                    continue;
                }

                float score = reach + actualDrop * 0.25f;
                if (score < bestScore)
                {
                    bestScore = score;
                    botPos = botHit.position;
                    found = true;
                }
            }
        }

        return found;
    }

    private bool TryFindWindowOrVaultPoint(Vector3 edgePoint, Vector3 startPos, Vector3 outDir, out Vector3 targetPos)
    {
        targetPos = Vector3.zero;

        // Only link across an actual low wall / windowsill (blocked near floor, open at chest/head height)
        Vector3 lowStart = new Vector3(startPos.x, startPos.y + 0.55f, startPos.z);
        Vector3 lowEnd = lowStart + outDir * 1.4f;
        if (!Physics.Linecast(lowStart, lowEnd, _surfaceMask, QueryTriggerInteraction.Ignore))
        {
            return false;
        }

        for (float reach = 1.5f; reach <= _windowJumpReach + 0.01f; reach += 0.6f)
        {
            Vector3 probe = new Vector3(edgePoint.x + outDir.x * reach, startPos.y, edgePoint.z + outDir.z * reach);
            if (!NavMesh.SamplePosition(probe, out NavMeshHit hit, _navSampleRadius, NavMesh.AllAreas))
            {
                continue;
            }

            if (Mathf.Abs(hit.position.y - startPos.y) > 0.7f)
            {
                continue;
            }

            float baseY = Mathf.Max(startPos.y, hit.position.y);
            bool openLow = !Physics.Linecast(
                new Vector3(startPos.x, baseY + _windowMinClearanceY, startPos.z),
                new Vector3(hit.position.x, baseY + _windowMinClearanceY, hit.position.z),
                _surfaceMask,
                QueryTriggerInteraction.Ignore);
            bool openHigh = !Physics.Linecast(
                new Vector3(startPos.x, baseY + _windowMaxClearanceY, startPos.z),
                new Vector3(hit.position.x, baseY + _windowMaxClearanceY, hit.position.z),
                _surfaceMask,
                QueryTriggerInteraction.Ignore);

            if (!openLow && !openHigh)
            {
                continue;
            }

            if (HasShortWalkablePath(startPos, hit.position))
            {
                continue;
            }

            targetPos = hit.position;
            return true;
        }

        return false;
    }

    private bool HasCeilingOrWallBlock(Vector3 topPos, Vector3 botPos)
    {
        Vector3 clearanceStart = new Vector3(topPos.x, topPos.y + _clearanceHeight, topPos.z);
        Vector3 clearanceEnd = new Vector3(botPos.x, topPos.y + _clearanceHeight, botPos.z);
        return Physics.Linecast(clearanceStart, clearanceEnd, _surfaceMask, QueryTriggerInteraction.Ignore);
    }

    private bool HasShortWalkablePath(Vector3 start, Vector3 end)
    {
        bool calculated = NavMesh.CalculatePath(start, end, NavMesh.AllAreas, _pathBuffer);
        if (!calculated || _pathBuffer.status != NavMeshPathStatus.PathComplete)
        {
            return false;
        }

        Vector3[] corners = _pathBuffer.corners;
        if (corners.Length < 2)
        {
            return false;
        }

        float pathLength = 0f;
        for (int i = 1; i < corners.Length; i++)
        {
            pathLength += Vector3.Distance(corners[i - 1], corners[i]);
        }

        float straightDistance = Mathf.Max(0.1f, Vector3.Distance(start, end));
        return pathLength <= straightDistance * _minShortcutRatio;
    }

    private void CreateLink(Vector3 topPos, Vector3 botPos, Vector3 outDir, float width)
    {
        Vector3 midPoint = (topPos + botPos) * 0.5f;
        Quaternion linkRotation = Quaternion.LookRotation(outDir, Vector3.up);
        Quaternion invRotation = Quaternion.Inverse(linkRotation);

        NavMeshLinkData linkData = new NavMeshLinkData
        {
            startPosition = invRotation * (topPos - midPoint),
            endPosition = invRotation * (botPos - midPoint),
            width = width,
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

    private static VertexKey QuantizeVertex(Vector3 position)
    {
        return new VertexKey(
            Mathf.RoundToInt(position.x / QuantizeStep),
            Mathf.RoundToInt(position.y / QuantizeStep),
            Mathf.RoundToInt(position.z / QuantizeStep));
    }

    private static VertexKey QuantizeCell(Vector3 position)
    {
        return new VertexKey(
            Mathf.RoundToInt(position.x / DedupeCellSize),
            Mathf.RoundToInt(position.y / DedupeCellSize),
            Mathf.RoundToInt(position.z / DedupeCellSize));
    }

    private readonly struct BoundaryEdge
    {
        public readonly Vector3 Start;
        public readonly Vector3 End;
        public readonly Vector3 OutDir;
        public readonly float Length;

        public BoundaryEdge(Vector3 start, Vector3 end, Vector3 outDir, float length)
        {
            Start = start;
            End = end;
            OutDir = outDir;
            Length = length;
        }
    }

    private struct EdgeRecord
    {
        public Vector3 Start;
        public Vector3 End;
        public Vector3 Centroid;
        public int Count;

        public EdgeRecord(Vector3 start, Vector3 end, Vector3 centroid, int count)
        {
            Start = start;
            End = end;
            Centroid = centroid;
            Count = count;
        }
    }

    private readonly struct VertexKey : IEquatable<VertexKey>
    {
        public readonly int X;
        public readonly int Y;
        public readonly int Z;

        public VertexKey(int x, int y, int z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public bool Equals(VertexKey other)
        {
            return X == other.X && Y == other.Y && Z == other.Z;
        }

        public override bool Equals(object obj)
        {
            return obj is VertexKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = X * 73856093;
                hash ^= Y * 19349663;
                hash ^= Z * 83492791;
                return hash;
            }
        }
    }

    private readonly struct EdgeKey : IEquatable<EdgeKey>
    {
        private readonly VertexKey _a;
        private readonly VertexKey _b;

        public EdgeKey(VertexKey k1, VertexKey k2)
        {
            if (Compare(k1, k2) <= 0)
            {
                _a = k1;
                _b = k2;
            }
            else
            {
                _a = k2;
                _b = k1;
            }
        }

        public bool Equals(EdgeKey other)
        {
            return _a.Equals(other._a) && _b.Equals(other._b);
        }

        public override bool Equals(object obj)
        {
            return obj is EdgeKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (_a.GetHashCode() * 397) ^ _b.GetHashCode();
            }
        }

        private static int Compare(VertexKey a, VertexKey b)
        {
            int cmp = a.X.CompareTo(b.X);
            if (cmp != 0)
            {
                return cmp;
            }

            cmp = a.Y.CompareTo(b.Y);
            if (cmp != 0)
            {
                return cmp;
            }

            return a.Z.CompareTo(b.Z);
        }
    }

    private readonly struct CellPairKey : IEquatable<CellPairKey>
    {
        private readonly VertexKey _a;
        private readonly VertexKey _b;

        public CellPairKey(VertexKey a, VertexKey b)
        {
            _a = a;
            _b = b;
        }

        public bool Equals(CellPairKey other)
        {
            return _a.Equals(other._a) && _b.Equals(other._b);
        }

        public override bool Equals(object obj)
        {
            return obj is CellPairKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                return (_a.GetHashCode() * 397) ^ _b.GetHashCode();
            }
        }
    }
}
