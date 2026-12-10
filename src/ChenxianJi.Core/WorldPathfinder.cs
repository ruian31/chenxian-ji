using System.Numerics;

namespace ChenxianJi.Core;

public sealed class WorldPathfinder
{
    private const float CellSize = 0.5f;
    private const int EdgesChecked = 1 << 8;
    private static readonly (int X, int Z)[] NeighborOffsets =
        [(1, 0), (-1, 0), (0, 1), (0, -1), (1, 1), (-1, 1), (1, -1), (-1, -1)];

    private readonly ZoneId _zone;
    private readonly Vector2 _origin;
    private readonly int _width;
    private readonly int _height;
    private readonly sbyte[] _walkable;
    private readonly ushort[] _edges;

    public WorldPathfinder(ZoneId zone)
    {
        _zone = zone;
        var (halfX, minZ, maxZ) = WorldCollisions.GetBounds(zone);
        _origin = new Vector2(-halfX, minZ);
        _width = (int)(2f * halfX / CellSize) + 1;
        _height = (int)((maxZ - minZ) / CellSize) + 1;
        _walkable = new sbyte[_width * _height];
        _edges = new ushort[_walkable.Length];
    }

    public Queue<Vector2>? FindPath(Vector2 start, Vector2 goal, IReadOnlyList<CircleCollider2D> movingObstacles)
    {
        if (!WorldCollisions.IsWalkable(goal.X, goal.Y, _zone) || !AvoidsActors(goal, goal, movingObstacles))
            return null;
        if (HasClearPath(start, goal, movingObstacles))
            return new Queue<Vector2>([goal]);

        // The exact start and goal connect to nearby cells instead of snapping to a grid point.
        var startLinks = FindLinks(start, movingObstacles);
        var goalLinks = FindLinks(goal, movingObstacles);
        if (startLinks.Count == 0 || goalLinks.Count == 0) return null;

        var goalIndex = _walkable.Length;
        var cost = new float[goalIndex + 1];
        Array.Fill(cost, float.PositiveInfinity);
        var parent = new int[cost.Length];
        var frontier = new PriorityQueue<int, float>();
        foreach (var (cell, distance) in startLinks)
        {
            parent[cell] = -1;
            cost[cell] = distance;
            frontier.Enqueue(cell, distance + Vector2.Distance(Position(cell), goal));
        }

        while (frontier.TryDequeue(out var cell, out var priority))
        {
            if (cell == goalIndex) return BuildPath(start, goal, parent, movingObstacles);

            var position = Position(cell);
            if (priority > cost[cell] + Vector2.Distance(position, goal)) continue;

            if (goalLinks.TryGetValue(cell, out var distance) && cost[cell] + distance < cost[goalIndex])
            {
                cost[goalIndex] = cost[cell] + distance;
                parent[goalIndex] = cell;
                frontier.Enqueue(goalIndex, cost[goalIndex]);
            }

            var edges = GetEdges(cell, position);
            for (int i = 0; i < NeighborOffsets.Length; i++)
            {
                if ((edges & (1 << i)) == 0) continue;

                var (dx, dz) = NeighborOffsets[i];
                var next = cell + dx + dz * _width;
                var nextPosition = Position(next);
                var nextCost = cost[cell] + Vector2.Distance(position, nextPosition);
                if (nextCost >= cost[next] || !AvoidsActors(position, nextPosition, movingObstacles)) continue;

                cost[next] = nextCost;
                parent[next] = cell;
                frontier.Enqueue(next, nextCost + Vector2.Distance(nextPosition, goal));
            }
        }

        return null;
    }

    private Dictionary<int, float> FindLinks(Vector2 point, IReadOnlyList<CircleCollider2D> movingObstacles)
    {
        var gridPosition = (point - _origin) / CellSize;
        int minX = (int)MathF.Floor(gridPosition.X) - 1;
        int minZ = (int)MathF.Floor(gridPosition.Y) - 1;
        var links = new Dictionary<int, float>();
        for (int z = Math.Max(0, minZ); z <= Math.Min(_height - 1, minZ + 3); z++)
        for (int x = Math.Max(0, minX); x <= Math.Min(_width - 1, minX + 3); x++)
        {
            var cell = x + z * _width;
            var position = Position(cell);
            if (IsWalkableCell(cell) && HasClearPath(point, position, movingObstacles))
                links[cell] = Vector2.Distance(point, position);
        }
        return links;
    }

    private ushort GetEdges(int cell, Vector2 position)
    {
        if (_edges[cell] != 0) return _edges[cell];

        // Cache static geometry per zone. Living actors are checked against each search separately.
        ushort edges = EdgesChecked;
        var x = cell % _width;
        var z = cell / _width;
        for (int i = 0; i < NeighborOffsets.Length; i++)
        {
            var (dx, dz) = NeighborOffsets[i];
            if ((uint)(x + dx) >= _width || (uint)(z + dz) >= _height) continue;

            var next = cell + dx + dz * _width;
            if (IsWalkableCell(next) && ClearsTerrain(position, Position(next)))
                edges |= (ushort)(1 << i);
        }
        return _edges[cell] = edges;
    }

    private bool IsWalkableCell(int cell)
    {
        if (_walkable[cell] == 0)
        {
            var position = Position(cell);
            _walkable[cell] = WorldCollisions.IsWalkable(position.X, position.Y, _zone) ? (sbyte)1 : (sbyte)-1;
        }
        return _walkable[cell] == 1;
    }

    private Vector2 Position(int cell) => _origin + new Vector2(cell % _width, cell / _width) * CellSize;

    private Queue<Vector2> BuildPath(Vector2 start, Vector2 goal, int[] parent, IReadOnlyList<CircleCollider2D> movingObstacles)
    {
        var reversedPath = new List<Vector2> { goal };
        for (int cell = parent[_walkable.Length]; cell >= 0; cell = parent[cell])
            reversedPath.Add(Position(cell));

        var path = new Queue<Vector2>();
        var anchor = start;
        for (int i = reversedPath.Count - 1; i >= 0;)
        {
            // Skip grid turns whenever the whole shortcut clears the same obstacles.
            int next = 0;
            while (next < i && !HasClearPath(anchor, reversedPath[next], movingObstacles)) next++;
            anchor = reversedPath[next];
            path.Enqueue(anchor);
            i = next - 1;
        }
        return path;
    }

    private bool HasClearPath(Vector2 from, Vector2 to, IReadOnlyList<CircleCollider2D> movingObstacles) =>
        AvoidsActors(from, to, movingObstacles) && ClearsTerrain(from, to);

    private bool ClearsTerrain(Vector2 from, Vector2 to)
    {
        // Sample between cells as well as along shortcuts, including at diagonal corners.
        int steps = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(from, to) / 0.125f));
        for (int i = 1; i < steps; i++)
        {
            var point = Vector2.Lerp(from, to, (float)i / steps);
            if (!WorldCollisions.IsWalkable(point.X, point.Y, _zone)) return false;
        }
        return true;
    }

    private static bool AvoidsActors(Vector2 from, Vector2 to, IReadOnlyList<CircleCollider2D> movingObstacles)
    {
        var delta = to - from;
        var lengthSquared = delta.LengthSquared();
        foreach (var actor in movingObstacles)
        {
            var center = new Vector2(actor.X, actor.Z);
            var t = lengthSquared > 0f ? Math.Clamp(Vector2.Dot(center - from, delta) / lengthSquared, 0f, 1f) : 0f;
            var clearance = WorldCollisions.PlayerRadius + actor.Radius - 0.001f;
            if (Vector2.DistanceSquared(from + t * delta, center) < clearance * clearance) return false;
        }
        return true;
    }
}
