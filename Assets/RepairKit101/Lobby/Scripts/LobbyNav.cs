using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

// Grid navigation for robots. Only hallway floor tiles are walkable, so offices stay safe.
public static class LobbyNav
{
    public const string HallwayTile = "floor_lobby";
    static readonly string[] SafeTiles = { "floor_wood", "floor_checker" };

    static Tilemap ground;
    static Scene builtFor;
    static readonly HashSet<Vector2Int> walkable = new HashSet<Vector2Int>();
    static readonly List<Vector2Int> walkableList = new List<Vector2Int>();
    static readonly Vector2Int[] Dirs = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };

    static bool Ensure()
    {
        var scene = SceneManager.GetActiveScene();
        if (builtFor == scene && ground != null) return true;
        builtFor = scene;
        walkable.Clear();
        walkableList.Clear();
        ground = null;
        foreach (var tm in Object.FindObjectsByType<Tilemap>())
            if (tm.name == "Ground") { ground = tm; break; }
        if (ground == null) return false;

        foreach (var c in ground.cellBounds.allPositionsWithin)
        {
            var t = ground.GetTile(c);
            if (t == null || t.name != HallwayTile) continue;
            Vector2 center = ground.GetCellCenterWorld(c);
            if (Blocked(center)) continue;
            var cell = new Vector2Int(c.x, c.y);
            walkable.Add(cell);
            walkableList.Add(cell);
        }
        return true;
    }

    // Props with solid colliders (benches, desks...) block a cell
    static bool Blocked(Vector2 center)
    {
        foreach (var col in Physics2D.OverlapBoxAll(center, new Vector2(0.8f, 0.6f), 0f))
        {
            if (col.isTrigger) continue;
            if (col.GetComponentInParent<EnemyRobot>() != null) continue;
            if (col.attachedRigidbody != null && col.attachedRigidbody.CompareTag("Player")) continue;
            if (col is EdgeCollider2D) continue; // map bounds
            return true;
        }
        return false;
    }

    public static Vector2Int Cell(Vector2 world)
    {
        if (!Ensure()) return Vector2Int.zero;
        var c = ground.WorldToCell(world);
        return new Vector2Int(c.x, c.y);
    }

    public static Vector2 Center(Vector2Int cell)
    {
        if (!Ensure()) return Vector2.zero;
        return ground.GetCellCenterWorld(new Vector3Int(cell.x, cell.y, 0));
    }

    public static bool IsHallway(Vector2 world) => Ensure() && walkable.Contains(Cell(world));

    public static bool IsSafeZone(Vector2 world)
    {
        if (!Ensure()) return false;
        var t = ground.GetTile(ground.WorldToCell(world));
        return t != null && System.Array.IndexOf(SafeTiles, t.name) >= 0;
    }

    public static Vector2Int NearestWalkable(Vector2 world)
    {
        Ensure();
        Vector2Int best = Cell(world);
        if (walkable.Contains(best)) return best;
        float bestD = float.MaxValue;
        foreach (var c in walkableList)
        {
            float d = (Center(c) - world).sqrMagnitude;
            if (d < bestD) { bestD = d; best = c; }
        }
        return best;
    }

    // Breadth-first search over walkable cells. Returns cell centers from start (excluded) to goal.
    public static List<Vector2> FindPath(Vector2Int start, Vector2Int goal)
    {
        var result = new List<Vector2>();
        if (!Ensure() || !walkable.Contains(start) || !walkable.Contains(goal)) return result;
        var from = new Dictionary<Vector2Int, Vector2Int> { [start] = start };
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var c = queue.Dequeue();
            if (c == goal) break;
            foreach (var d in Dirs)
            {
                var n = c + d;
                if (!walkable.Contains(n) || from.ContainsKey(n)) continue;
                from[n] = c;
                queue.Enqueue(n);
            }
        }
        if (!from.ContainsKey(goal)) return result;
        for (var c = goal; c != start; c = from[c]) result.Add(Center(c));
        result.Reverse();
        return result;
    }

    // A random walkable cell a few steps away, for wandering
    public static Vector2Int RandomCellNear(Vector2Int origin, int minSteps, int maxSteps)
    {
        if (!Ensure() || walkableList.Count == 0) return origin;
        for (int i = 0; i < 20; i++)
        {
            var c = walkableList[Random.Range(0, walkableList.Count)];
            int steps = Mathf.Abs(c.x - origin.x) + Mathf.Abs(c.y - origin.y);
            if (steps >= minSteps && steps <= maxSteps) return c;
        }
        return walkableList[Random.Range(0, walkableList.Count)];
    }
}
