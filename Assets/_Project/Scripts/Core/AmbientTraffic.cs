using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 【A，2026-12-20】街區馬路的車流（純裝飾）：幾台車繞著街區慢慢開。主街（z = 0）只會橫越，不會開進去。
/// - 靠右行駛，六條固定路線彼此不交叉，同一條路線的車會保持車距，不會相撞。
/// - 慢慢加速、煞車；轉彎前減速、打方向燈；有時在路口停一下再走；煞車時煞車燈變亮、車頭微微下沉。
/// - 玩家走得到 x = -12、x = 132 這兩條路（隱形牆內側是 x -14～134、z -38～34）：經過這裡的車有碰撞體，
///   前面有人就煞車等人走開，等太久會輕按喇叭。不會撞傷玩家，也不影響任何遊戲數值；遊戲暫停時車也會停。
/// 用選單 Tools/Smokee/A - 12-20 外圍馬路：加入車流 建立，不用手動掛。
/// </summary>
public class AmbientTraffic : MonoBehaviour
{
    [Header("車子")]
    [Tooltip("一般車子的 Prefab（隨機順序輪流使用），車頭要朝 +Z")]
    [SerializeField] private GameObject[] _carPrefabs;
    [Tooltip("大型車（貨車）。只會在最外圈出現一台；留空就不放")]
    [SerializeField] private GameObject _truckPrefab;

    [Header("數量（改了要重新 Play）")]
    [Tooltip("最外圈馬路的車數")]
    [SerializeField, Range(0, 8)] private int _outerCount = 3;
    [Tooltip("中間街區的車數（繞著玩家活動範圍，會開過 x = -12 和 x = 132 這兩條路）")]
    [SerializeField, Range(0, 8)] private int _centerCount = 3;
    [Tooltip("西邊、東邊街區各幾台（開過同樣兩條路的另一個車道）")]
    [SerializeField, Range(0, 4)] private int _sideCount = 1;
    [Tooltip("北邊、南邊街區各幾台")]
    [SerializeField, Range(0, 4)] private int _blockCount = 1;

    [Header("開車方式")]
    [Tooltip("直路速度（公尺／秒），每台車隨機。6 = 時速約 22 公里")]
    [SerializeField] private Vector2 _speedRange = new Vector2(5f, 7f);
    [Tooltip("轉彎速度（公尺／秒）")]
    [SerializeField] private float _turnSpeed = 3f;
    [Tooltip("加速快慢（公尺／秒²）")]
    [SerializeField] private float _acceleration = 1.3f;
    [Tooltip("煞車快慢（公尺／秒²）")]
    [SerializeField] private float _braking = 2.5f;
    [Tooltip("到路口時停下來的機率（0–1）")]
    [SerializeField, Range(0f, 1f)] private float _stopChance = 0.35f;
    [Tooltip("停在路口幾秒（隨機範圍）")]
    [SerializeField] private Vector2 _stopSeconds = new Vector2(1.5f, 3.5f);
    [Tooltip("和前車至少保持幾公尺")]
    [SerializeField] private float _minGap = 4f;
    [Tooltip("禮讓行人：停在人前面幾公尺")]
    [SerializeField] private float _personGap = 2.5f;
    [Tooltip("喇叭音量（0 = 不按喇叭）")]
    [SerializeField, Range(0f, 1f)] private float _hornVolume = 0.35f;

    [Header("車燈材質（選單自動建立）")]
    [SerializeField] private Material _headlightMaterial;
    [SerializeField] private Material _tailDimMaterial;
    [SerializeField] private Material _tailBrightMaterial;
    [SerializeField] private Material _indicatorMaterial;

    [Header("馬路（選單自動量）")]
    [Tooltip("路面高度")]
    [SerializeField] private float _roadY = 0.126f;

    private const float StopBeforeCorner = 3f;
    private const float IndicatorDistance = 18f;

    /// <summary>一條封閉路線：圓角長方形，照距離取位置。</summary>
    private class Route
    {
        public readonly List<Vector3> Points = new List<Vector3>();
        public readonly List<float> Distances = new List<float>();
        public readonly List<float> CornerStarts = new List<float>();
        public readonly List<float> CornerEnds = new List<float>();
        public bool TurnsRight;
        public float Length;
        public readonly List<Car> Cars = new List<Car>();

        public void Add(Vector3 point)
        {
            if (Points.Count > 0) Length += Vector3.Distance(Points[Points.Count - 1], point);
            Points.Add(point);
            Distances.Add(Length);
        }

        public Vector3 At(float distance)
        {
            distance = Mathf.Repeat(distance, Length);
            int index = Distances.BinarySearch(distance);
            if (index < 0) index = ~index;
            index = Mathf.Clamp(index, 1, Points.Count - 1);
            float t = Mathf.InverseLerp(Distances[index - 1], Distances[index], distance);
            return Vector3.Lerp(Points[index - 1], Points[index], t);
        }
    }

    private class Car
    {
        public Transform Root;      // 位置與方向
        public Transform Body;      // 車身傾斜
        public Renderer[] TailLights;
        public GameObject Indicators;
        public float Distance;      // 車子中心在路線上的距離
        public float HalfLength;
        public float Cruise;
        public float Speed;
        public int Corner;          // 下一個（或正在轉的）彎
        public bool WillStop;
        public float StopTimer;
        public float Pitch;
        public float Roll;
        public float LastYaw;
        public float Phase;
        public bool Braking;
        public float HalfWidth;
        public float WaitPerson;    // 已經等人幾秒
    }

    private readonly List<Route> _routes = new List<Route>();

    private void Start()
    {
        BuildRoutes();
        int next = Random.Range(0, 100);
        for (int i = 0; i < _routes.Count; i++)
        {
            int count = i == 0 ? _outerCount : i == 1 ? _centerCount : i <= 3 ? _sideCount : _blockCount;
            float offset = Random.value;
            for (int c = 0; c < count; c++)
            {
                GameObject prefab = i == 0 && c == 0 && _truckPrefab != null ? _truckPrefab : NextCar(ref next);
                if (prefab == null) continue;
                // 平均分散在路線上，再加一點點隨機，不會一開場就擠在一起
                float at = (c + offset + Random.Range(-0.12f, 0.12f)) / count;
                CreateCar(_routes[i], prefab, Mathf.Repeat(at, 1f) * _routes[i].Length, i >= 1 && i <= 3);
            }
            _routes[i].Cars.Sort((a, b) => a.Distance.CompareTo(b.Distance));
        }
    }

    private GameObject NextCar(ref int next)
    {
        return _carPrefabs == null || _carPrefabs.Length == 0 ? null : _carPrefabs[next++ % _carPrefabs.Length];
    }

    private void BuildRoutes()
    {
        _routes.Clear();
        // 馬路中心線 x = -48、-12、132、172，z = ±44、±88；車道中心離中心線 2 公尺，全部靠右。
        // 除了最外圈，每條路線都順時針繞一個街區：只會右轉、各走各的車道，所以不會互相切到。
        _routes.Add(CreateRoute(-50f, 174f, -90f, 90f, 6f, false));  // 最外圈，逆時針
        _routes.Add(CreateRoute(-10f, 130f, -42f, 42f, 3.5f, true)); // 中間街區（玩家所在的街區）
        _routes.Add(CreateRoute(-46f, -14f, -42f, 42f, 3.5f, true)); // 西邊街區
        _routes.Add(CreateRoute(134f, 170f, -42f, 42f, 3.5f, true)); // 東邊街區
        _routes.Add(CreateRoute(-10f, 130f, 46f, 86f, 3.5f, true));  // 北邊街區
        _routes.Add(CreateRoute(-10f, 130f, -86f, -46f, 3.5f, true)); // 南邊街區
    }

    private Route CreateRoute(float xMin, float xMax, float zMin, float zMax, float radius, bool clockwise)
    {
        Vector3[] corners =
        {
            new Vector3(xMin, _roadY, zMin), new Vector3(xMax, _roadY, zMin),
            new Vector3(xMax, _roadY, zMax), new Vector3(xMin, _roadY, zMax),
        };
        if (clockwise) System.Array.Reverse(corners);

        Route route = new Route { TurnsRight = clockwise };
        const int steps = 10;
        for (int i = 0; i < 4; i++)
        {
            Vector3 corner = corners[i];
            Vector3 incoming = (corner - corners[(i + 3) % 4]).normalized;
            Vector3 outgoing = (corners[(i + 1) % 4] - corner).normalized;
            Vector3 center = corner - incoming * radius + outgoing * radius;
            for (int s = 0; s <= steps; s++)
            {
                float angle = s / (float)steps * Mathf.PI * 0.5f;
                route.Add(center - outgoing * (Mathf.Cos(angle) * radius) + incoming * (Mathf.Sin(angle) * radius));
                if (s == 0) route.CornerStarts.Add(route.Length);
            }
            route.CornerEnds.Add(route.Length);
        }
        route.Add(route.Points[0]); // 接回起點
        return route;
    }

    private void CreateCar(Route route, GameObject prefab, float distance, bool nearPlayer)
    {
        Transform root = new GameObject("TrafficCar_" + prefab.name).transform;
        root.SetParent(transform, false);
        GameObject body = Instantiate(prefab, root, false);
        body.transform.localPosition = Vector3.zero;
        body.transform.localRotation = Quaternion.identity;
        foreach (Collider collider in body.GetComponentsInChildren<Collider>(true)) collider.enabled = false;

        MeshFilter mesh = body.GetComponentInChildren<MeshFilter>();
        Bounds bounds = mesh != null && mesh.sharedMesh != null
            ? mesh.sharedMesh.bounds
            : new Bounds(new Vector3(0f, 0.75f, 0f), new Vector3(1.8f, 1.5f, 4.4f));

        Car car = new Car
        {
            Root = root,
            Body = body.transform,
            Distance = distance,
            HalfLength = bounds.extents.z,
            HalfWidth = bounds.extents.x,
            Cruise = Random.Range(_speedRange.x, _speedRange.y),
            Phase = Random.Range(0f, 10f),
        };
        car.Speed = car.Cruise;
        AddLights(car, bounds, route.TurnsRight);
        if (nearPlayer)
        {
            // 玩家走得到的路：車子是實心的，不會穿過去
            Rigidbody rb = root.gameObject.AddComponent<Rigidbody>();
            rb.isKinematic = true;
            rb.useGravity = false;
            BoxCollider box = root.gameObject.AddComponent<BoxCollider>();
            box.center = bounds.center;
            box.size = bounds.size;
        }

        // 一開始的下一個彎
        car.Corner = 0;
        while (car.Corner < 4 && route.CornerEnds[car.Corner] <= distance) car.Corner++;
        car.Corner %= 4;
        car.WillStop = Random.value < _stopChance;

        route.Cars.Add(car);
        PlaceCar(route, car, 0f, 0f);
        car.LastYaw = car.Root.eulerAngles.y;
    }

    private void AddLights(Car car, Bounds bounds, bool turnsRight)
    {
        float x = bounds.extents.x * 0.68f;
        float y = Mathf.Min(0.65f, bounds.size.y * 0.42f);
        float front = bounds.max.z - 0.06f;
        float back = bounds.min.z + 0.06f;
        Vector3 size = new Vector3(0.26f, 0.14f, 0.16f);

        AddLight(car.Body, "Headlight_L", new Vector3(-x, y, front), size, _headlightMaterial);
        AddLight(car.Body, "Headlight_R", new Vector3(x, y, front), size, _headlightMaterial);
        car.TailLights = new[]
        {
            AddLight(car.Body, "TailLight_L", new Vector3(-x, y + 0.1f, back), size, _tailDimMaterial),
            AddLight(car.Body, "TailLight_R", new Vector3(x, y + 0.1f, back), size, _tailDimMaterial),
        };

        Transform indicators = new GameObject("Indicators").transform;
        indicators.SetParent(car.Body, false);
        float side = (bounds.extents.x - 0.06f) * (turnsRight ? 1f : -1f);
        Vector3 small = new Vector3(0.16f, 0.12f, 0.2f);
        AddLight(indicators, "Front", new Vector3(side, y, front - 0.02f), small, _indicatorMaterial);
        AddLight(indicators, "Back", new Vector3(side, y + 0.1f, back + 0.02f), small, _indicatorMaterial);
        car.Indicators = indicators.gameObject;
        car.Indicators.SetActive(false);
    }

    private static Renderer AddLight(Transform parent, string lightName, Vector3 position, Vector3 size, Material material)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = lightName;
        cube.GetComponent<Collider>().enabled = false;
        Destroy(cube.GetComponent<Collider>());
        cube.transform.SetParent(parent, false);
        cube.transform.localPosition = position;
        cube.transform.localScale = size;
        Renderer renderer = cube.GetComponent<Renderer>();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        if (material != null) renderer.sharedMaterial = material;
        else renderer.enabled = false;
        return renderer;
    }

    private void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.1f);
        if (dt <= 0f) return; // 暫停中

        foreach (Route route in _routes)
        {
            for (int i = 0; i < route.Cars.Count; i++)
            {
                Car leader = route.Cars.Count > 1 ? route.Cars[(i + 1) % route.Cars.Count] : null;
                DriveCar(route, route.Cars[i], leader, dt);
            }
        }
    }

    private void DriveCar(Route route, Car car, Car leader, float dt)
    {
        float front = car.Distance + car.HalfLength;
        bool inCorner = IsInCorner(route, car);
        float toCorner = inCorner ? 0f : Mathf.Repeat(route.CornerStarts[car.Corner] - front, route.Length);
        // 車頭剛過彎道起點、車身還沒進彎：算已經到了
        if (toCorner > route.Length * 0.9f) toCorner = 0f;

        float target = Mathf.Min(car.Cruise, SpeedToReach(_turnSpeed, toCorner));

        // 在路口停一下
        if (car.WillStop && !inCorner)
        {
            float toStop = toCorner - StopBeforeCorner;
            target = Mathf.Min(target, toStop <= 0.15f ? 0f : Mathf.Max(0.4f, SpeedToReach(0f, toStop)));
            if (car.Speed < 0.05f && toStop <= 0.3f)
            {
                car.StopTimer += dt;
                if (car.StopTimer >= Mathf.Lerp(_stopSeconds.x, _stopSeconds.y, Mathf.Repeat(car.Phase, 1f)))
                {
                    car.WillStop = false;
                    car.StopTimer = 0f;
                }
            }
        }

        // 跟前車保持距離
        if (leader != null)
        {
            float gap = Mathf.Repeat(leader.Distance - car.Distance, route.Length) - leader.HalfLength - car.HalfLength - _minGap;
            target = gap <= 0f ? 0f : Mathf.Min(target, SpeedToReach(leader.Speed, gap));
        }

        // 禮讓行人
        float personDistance = DistanceToPerson(car);
        if (personDistance < float.MaxValue)
        {
            float room = personDistance - _personGap;
            target = room <= 0.1f ? 0f : Mathf.Min(target, SpeedToReach(0f, room));
            if (car.Speed < 0.05f)
            {
                car.WaitPerson += dt;
                if (car.WaitPerson > 3f)
                {
                    car.WaitPerson = -4f; // 下一次最快再等 7 秒
                    Honk(car);
                }
            }
        }
        else
        {
            car.WaitPerson = 0f;
        }

        float before = car.Speed;
        car.Speed = Mathf.MoveTowards(car.Speed, target, (target < car.Speed ? _braking * 1.3f : _acceleration) * dt);
        float acceleration = (car.Speed - before) / dt;
        car.Distance = Mathf.Repeat(car.Distance + car.Speed * dt, route.Length);

        // 整台車離開彎道後，看下一個彎
        float pastEnd = Mathf.Repeat(car.Distance - car.HalfLength - route.CornerEnds[car.Corner], route.Length);
        if (pastEnd < 10f)
        {
            car.Corner = (car.Corner + 1) % 4;
            car.WillStop = Random.value < _stopChance;
            car.StopTimer = 0f;
            car.Phase = Random.Range(0f, 10f);
        }

        PlaceCar(route, car, acceleration, dt);

        bool braking = acceleration < -0.3f || car.Speed < 0.05f;
        if (braking != car.Braking)
        {
            car.Braking = braking;
            foreach (Renderer tail in car.TailLights)
            {
                if (_tailBrightMaterial != null) tail.sharedMaterial = braking ? _tailBrightMaterial : _tailDimMaterial;
            }
        }

        bool indicate = (inCorner || toCorner < IndicatorDistance) && Mathf.Repeat(Time.time + car.Phase, 0.8f) < 0.4f;
        if (car.Indicators.activeSelf != indicate) car.Indicators.SetActive(indicate);
    }

    private readonly Collider[] _people = new Collider[16];
    private Transform _player;

    /// <summary>車子正前方有人（玩家、NPC、菸怪）時，回傳車頭到人的距離；沒有人回傳 float.MaxValue。</summary>
    private float DistanceToPerson(Car car)
    {
        if (car.Root.position.z < -46f || car.Root.position.z > 46f) return float.MaxValue; // 人到不了
        const float look = 14f;
        Vector3 center = car.Root.position + car.Root.forward * (car.HalfLength + look * 0.5f) + Vector3.up;
        Vector3 half = new Vector3(car.HalfWidth + 0.5f, 0.9f, look * 0.5f);
        int count = Physics.OverlapBoxNonAlloc(center, half, _people, car.Root.rotation, ~0, QueryTriggerInteraction.Ignore);
        float nearest = float.MaxValue;
        for (int i = 0; i < count; i++)
        {
            Collider person = _people[i];
            if (!(person is CharacterController) && !(person is CapsuleCollider)) continue; // 人都是膠囊形
            if (person.transform.IsChildOf(transform)) continue;
            float ahead = car.Root.InverseTransformPoint(person.bounds.center).z - car.HalfLength - person.bounds.extents.z;
            nearest = Mathf.Min(nearest, Mathf.Max(0f, ahead));
        }
        return nearest;
    }

    private void Honk(Car car)
    {
        if (_hornVolume <= 0f) return;
        GameManager manager = GameManager.Instance;
        if (manager != null && (manager.State != GameState.Playing || manager.IsInterrupted)) return; // 對話、過場不吵
        if (_player == null)
        {
            PlayerController controller = FindFirstObjectByType<PlayerController>();
            if (controller == null) return;
            _player = controller.transform;
        }
        float near = 1f - Mathf.Clamp01(Vector3.Distance(_player.position, car.Root.position) / 25f);
        if (near > 0.05f) UStageAudio.Cue("car-horn", _hornVolume * near);
    }

    /// <summary>車身有沒有碰到目前這個彎。</summary>
    private static bool IsInCorner(Route route, Car car)
    {
        float length = route.CornerEnds[car.Corner] - route.CornerStarts[car.Corner];
        float into = Mathf.Repeat(car.Distance + car.HalfLength - route.CornerStarts[car.Corner], route.Length);
        return into < length + car.HalfLength * 2f;
    }

    /// <summary>還有 distance 公尺要降到 endSpeed，現在最快可以開多快。</summary>
    private float SpeedToReach(float endSpeed, float distance)
    {
        return Mathf.Sqrt(endSpeed * endSpeed + 2f * _braking * 0.7f * Mathf.Max(0f, distance));
    }

    private void PlaceCar(Route route, Car car, float acceleration, float dt)
    {
        // 前輪、後輪各自跟著路線走，轉彎時車身方向才自然
        float axle = car.HalfLength * 0.6f;
        Vector3 frontAxle = route.At(car.Distance + axle);
        Vector3 rearAxle = route.At(car.Distance - axle);
        Vector3 forward = frontAxle - rearAxle;
        if (forward.sqrMagnitude < 0.0001f) return;
        car.Root.SetPositionAndRotation((frontAxle + rearAxle) * 0.5f, Quaternion.LookRotation(forward));
        if (dt <= 0f) return;

        // 煞車車頭下沉、加速車頭上抬、轉彎往外側傾；開動時輕微震動
        float yaw = car.Root.eulerAngles.y;
        float yawRate = Mathf.DeltaAngle(car.LastYaw, yaw) / dt;
        car.LastYaw = yaw;
        float blend = 1f - Mathf.Exp(-4f * dt);
        car.Pitch = Mathf.Lerp(car.Pitch, Mathf.Clamp(-acceleration * 0.5f, -1.2f, 1.5f), blend);
        car.Roll = Mathf.Lerp(car.Roll, Mathf.Clamp(yawRate * car.Speed * 0.012f, -2f, 2f), blend);
        float bump = Mathf.Sin((Time.time + car.Phase) * 11f) * 0.006f * Mathf.Clamp01(car.Speed / 4f);
        car.Body.localRotation = Quaternion.Euler(car.Pitch, 0f, car.Roll);
        car.Body.localPosition = new Vector3(0f, bump, 0f);
    }

    private void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying) BuildRoutes();
        Gizmos.color = Color.yellow;
        foreach (Route route in _routes)
        {
            for (int i = 1; i < route.Points.Count; i++)
            {
                Gizmos.DrawLine(route.Points[i - 1] + Vector3.up * 0.3f, route.Points[i] + Vector3.up * 0.3f);
            }
        }
    }
}
