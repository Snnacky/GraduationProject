using UnityEngine;

namespace AccessMaze
{
    [DisallowMultipleComponent]
    public sealed class GuardNavigator : MonoBehaviour
    {
        public GuardSettings Settings;
        public DoorDevice Door;
        public Collider2D Occupant;
        public bool Unreachable { get; private set; }
        private bool[] walkable;
        private int[] visited;
        private int[] parent;
        private int[] queue;
        private Vector2[] path;
        private int columns;
        private int rows;
        private int generation;
        private int pathIndex = -1;
        private float repathTime;
        private bool dirty = true;
        private ContactFilter2D filter;
        private readonly Collider2D[] overlaps = new Collider2D[1];
        private readonly RaycastHit2D[] hits = new RaycastHit2D[1];

        private void Awake()
        {
            columns = Mathf.CeilToInt(Settings.Bounds.width / Settings.CellSize);
            rows = Mathf.CeilToInt(Settings.Bounds.height / Settings.CellSize);
            int size = columns * rows;
            walkable = new bool[size];
            visited = new int[size];
            parent = new int[size];
            queue = new int[size];
            path = new Vector2[size];
            filter = new ContactFilter2D { useLayerMask = true, layerMask = Settings.ObstacleMask, useTriggers = false };
        }

        private void OnEnable()
        {
            if (Door == null) return;
            Door.StateChanged += Invalidate;
            Door.RegisterOccupant(Occupant);
        }
        private void OnDisable()
        {
            if (Door == null) return;
            Door.StateChanged -= Invalidate;
            Door.UnregisterOccupant(Occupant);
        }
        private void Invalidate() { dirty = true; repathTime = 0f; }

        public void ResetPath()
        {
            Unreachable = false;
            pathIndex = -1;
            repathTime = 0f;
        }

        public bool Clear(Vector2 from, Vector2 to)
        {
            Vector2 offset = to - from;
            float distance = offset.magnitude;
            // 保留物理查询接触容差，防止连续扫掠沿墙角积累微小嵌入。
            return distance < 0.001f || Physics2D.CircleCast(from, Settings.Radius + 0.02f, offset / distance, filter, hits, distance) == 0;
        }

        public void Move(Vector2 destination, float speed, float deltaTime)
        {
            if (deltaTime <= 0f) return;
            Vector2 position = transform.position;
            repathTime -= deltaTime;
            if (dirty) Rebuild();
            Vector2 target = destination;
            if (!Clear(position, destination))
            {
                if (repathTime <= 0f)
                {
                    Plan(position, destination);
                    repathTime = Settings.RepathInterval;
                }
                if (pathIndex < 0) return;
                while (pathIndex > 0 && Clear(position, path[pathIndex - 1])) pathIndex--;
                target = path[pathIndex];
                if (Vector2.SqrMagnitude(position - target) < 0.0025f)
                {
                    pathIndex--;
                    if (pathIndex < 0) return;
                    target = path[pathIndex];
                }
            }
            else Unreachable = false;
            Vector2 next = Vector2.MoveTowards(position, target, speed * deltaTime);
            // 每次移动都扫掠实体半径，门在路径规划后关闭也不会穿过。
            if (Clear(position, next)) transform.position = new Vector3(next.x, next.y, transform.position.z);
            else repathTime = 0f;
        }

        private void Rebuild()
        {
            Physics2D.SyncTransforms();
            for (int i = 0; i < walkable.Length; i++)
                walkable[i] = Physics2D.OverlapCircle(Center(i), Settings.Radius + 0.025f, filter, overlaps) == 0;
            dirty = false;
        }

        private Vector2 Center(int index) => Settings.Bounds.min + new Vector2(
            (index % columns + 0.5f) * Settings.CellSize, (index / columns + 0.5f) * Settings.CellSize);

        private int Nearest(Vector2 point)
        {
            int best = -1;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < walkable.Length; i++)
            {
                if (!walkable[i]) continue;
                float candidate = (Center(i) - point).sqrMagnitude;
                if (candidate >= distance || !Clear(point, Center(i))) continue;
                best = i;
                distance = candidate;
            }
            return best;
        }

        private void Plan(Vector2 position, Vector2 destination)
        {
            pathIndex = -1;
            Unreachable = true;
            int start = Nearest(position);
            int goal = Nearest(destination);
            if (start < 0 || goal < 0) return;
            if (++generation == int.MaxValue) { System.Array.Clear(visited, 0, visited.Length); generation = 1; }
            int head = 0;
            int tail = 0;
            queue[tail++] = start;
            visited[start] = generation;
            while (head < tail)
            {
                int current = queue[head++];
                if (current == goal)
                {
                    for (int node = goal; node != start; node = parent[node]) path[++pathIndex] = Center(node);
                    Unreachable = false;
                    return;
                }
                int x = current % columns;
                int y = current / columns;
                if (x > 0) Enqueue(current - 1, current, ref tail);
                if (x + 1 < columns) Enqueue(current + 1, current, ref tail);
                if (y > 0) Enqueue(current - columns, current, ref tail);
                if (y + 1 < rows) Enqueue(current + columns, current, ref tail);
            }
        }

        private void Enqueue(int next, int previous, ref int tail)
        {
            if (!walkable[next] || visited[next] == generation || !Clear(Center(previous), Center(next))) return;
            visited[next] = generation;
            parent[next] = previous;
            queue[tail++] = next;
        }
    }
}
