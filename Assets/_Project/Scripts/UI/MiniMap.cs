using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>以玩家為中心的平面小地圖；只讀核心清單與狀態，不保存遊戲進度。</summary>
public class MiniMap : MonoBehaviour
{
    [Header("場景引用")]
    [Tooltip("玩家根物件；留空時尋找既有 PlayerController。")]
    [SerializeField] private Transform _player;
    [Tooltip("場景內的吸菸室，可指定多個；不會自動建立場景物件。")]
    [SerializeField] private Transform[] _smokingRooms = new Transform[0];
    [Header("小地圖介面")]
    [Tooltip("地圖外框。")]
    [SerializeField] private RectTransform _panel;
    [Tooltip("固定在小地圖原位置的滑鼠感應區。")]
    [SerializeField] private RectTransform _compactHitArea;
    [Tooltip("標記繪圖區。")]
    [SerializeField] private RectTransform _plot;
    [Tooltip("標記範本，根物件需有 Image，子物件需有 TMP_Text。")]
    [SerializeField] private RectTransform _markerTemplate;
    [Tooltip("玩家圖示。")]
    [SerializeField] private RectTransform _playerMarker;
    [Tooltip("指北標記，會隨玩家轉向改變位置。")]
    [SerializeField] private RectTransform _northMarker;
    [Tooltip("小地圖所在的 Canvas。")]
    [SerializeField] private Canvas _canvas;
    [Header("範圍與尺寸")]
    [Tooltip("地圖中心到邊緣的水平距離（公尺）。超出範圍的標記隱藏。")]
    [SerializeField] private float _rangeMeters = 50f;
    [Tooltip("平常顯示尺寸；依 Canvas 參考解析度計算。")]
    [SerializeField] private Vector2 _compactSize = new Vector2(340, 390);
    [Tooltip("放大時的最大尺寸，仍會限制在畫面內。")]
    [SerializeField] private Vector2 _expandedSize = new Vector2(700, 760);
    [Header("自動縮放（2026-12-17 A 修改）")]
    [Tooltip("自動縮放時，地圖半徑最小幾公尺（標記很近時不會放太大）。")]
    [SerializeField] private float _minRangeMeters = 20f;
    [Tooltip("自動縮放時，地圖半徑最大幾公尺；更遠的標記貼在地圖邊緣當方向指示。")]
    [SerializeField] private float _maxRangeMeters = 100f;
    [Tooltip("最遠的標記離地圖邊緣保留多少比例的空間。")]
    [SerializeField] private float _rangePadding = 1.15f;
    [Tooltip("縮放變化的速度，越大越快。")]
    [SerializeField] private float _zoomLerpSpeed = 3f;
    private sealed class Marker
    {
        public RectTransform Rect;
        public Image Image;
        public TMP_Text Label;
    }
    private readonly Dictionary<int, Marker> _markers = new Dictionary<int, Marker>();
    private readonly HashSet<int> _seen = new HashSet<int>();
    private readonly List<int> _removed = new List<int>();
    private bool _expanded;
    private RectTransform _streetRect;
    private UWorldMapData _streetData;
    private int _baseSortOrder;
    private float _currentRange = -1f;
    private readonly Dictionary<int, Vector3> _roomCenters = new Dictionary<int, Vector3>();
    private struct Entry { public Object Source; public Vector3 Position; public string Kind; public string Label; public Color Color; public bool CountsForZoom; }
    private readonly List<Entry> _entries = new List<Entry>();
    private Camera EventCamera => _canvas && _canvas.renderMode != RenderMode.ScreenSpaceOverlay ? _canvas.worldCamera : null;

    /// <summary>目前是否放大；僅供介面及驗證讀取。</summary>
    public bool IsExpanded => _expanded;

    private void Awake()
    {
        ApplyRoundStyle();
        if (_canvas) _baseSortOrder = _canvas.sortingOrder;
        if (_markerTemplate) _markerTemplate.gameObject.SetActive(false);
    }
    private bool CircleContains(RectTransform rect,Vector2 screen){if(!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect,screen,EventCamera,out Vector2 local))return false;Vector2 center=rect.rect.center;return new Vector2((local.x-center.x)/(rect.rect.width*.5f),(local.y-center.y)/(rect.rect.height*.5f)).sqrMagnitude<=1;}
    /// <summary>圓形平面地圖；保留原本標記、Tab 放大及滑鼠移入操作。</summary>
    public void ApplyRoundStyle()
    {
        _compactSize=new Vector2(300,300);_expandedSize=new Vector2(680,680);if(!_panel||!_plot)return;
        var image=_panel.GetComponent<Image>();if(image){image.sprite=UArtTheme.Art("map-circle");image.type=Image.Type.Simple;image.color=Color.white;}
        _plot.SetParent(_panel,false);_plot.localScale=Vector3.one;var fitter=_plot.GetComponent<AspectRatioFitter>();if(fitter)fitter.enabled=false;
        _plot.anchorMin=Vector2.zero;_plot.anchorMax=Vector2.one;_plot.offsetMin=new Vector2(4,4);_plot.offsetMax=new Vector2(-4,-4);var area=_plot.GetComponent<Image>();if(!area)area=_plot.gameObject.AddComponent<Image>();area.sprite=UArtTheme.Art("circle-mask");area.color=Color.white;area.raycastTarget=false;var mask=_plot.GetComponent<Mask>();if(!mask)mask=_plot.gameObject.AddComponent<Mask>();mask.showMaskGraphic=false;
        foreach(Image child in _panel.GetComponentsInChildren<Image>(true))if(child!=image&&child!=area&&child.transform!=_playerMarker&&!child.transform.IsChildOf(_plot))child.enabled=false;
        foreach(TMP_Text label in _panel.GetComponentsInChildren<TMP_Text>(true))if(label.name=="Title")label.gameObject.SetActive(false);
        foreach(Transform child in _plot)if(child.name.StartsWith("Grid"))child.gameObject.SetActive(false);
        if(_playerMarker){var arrow=_playerMarker.GetComponent<Image>();if(!arrow)arrow=_playerMarker.gameObject.AddComponent<Image>();arrow.sprite=UArtTheme.Art("player");arrow.color=Color.white;foreach(var label in _playerMarker.GetComponentsInChildren<TMP_Text>(true))label.enabled=false;}
        _streetData=Resources.Load<UWorldMapData>("UWorldMapData");
        var street=_plot.Find("UArtStreetMap");var streetImage=street?street.GetComponent<Image>():CUIBuilder.Image(_plot,"UArtStreetMap",new Vector2(1000,1000),Vector2.zero,Color.white);_streetRect=streetImage.rectTransform;_streetRect.SetAsFirstSibling();streetImage.raycastTarget=false;if(_streetData)streetImage.sprite=_streetData.Streets;streetImage.enabled=_streetData&&_streetData.Streets;
        if(_markerTemplate)_markerTemplate.sizeDelta=new Vector2(42,42);if(_playerMarker)_playerMarker.sizeDelta=new Vector2(40,40);
        SetExpanded(_expanded);
    }
    private void Update()
    {
        if (!_player)
        {
            PlayerController player = FindFirstObjectByType<PlayerController>();
            if (player) _player = player.transform;
        }
        if (!_panel || !_compactHitArea || !_plot || !_markerTemplate || !_canvas) return;
        // 2026-12-17（A 修改）：對話、小遊戲、道具取得畫面、過場、暫停選單等視窗開著時不放大，避免誤觸
        bool blocked = IsWindowOpen();
        bool hover = false;
        if (!blocked && Mouse.current != null && Cursor.lockState != CursorLockMode.Locked)
        {
            Vector2 pointer = Mouse.current.position.ReadValue();
            hover = CircleContains(_compactHitArea,pointer)
                || (_expanded && CircleContains(_panel,pointer));
        }
        bool tab = !blocked && Keyboard.current != null && Keyboard.current.tabKey.isPressed;
        SetExpanded(tab || hover);
        RefreshMarkers();
    }
    private void SetExpanded(bool expanded)
    {
        _expanded = expanded;
        _canvas.sortingOrder = expanded ? Mathf.Max(400, _baseSortOrder) : _baseSortOrder;
        // I3（A 依組長決定修改）：平常放在畫面左上角（原本右上角）；放大時仍在正中間
        _panel.pivot = expanded ? new Vector2(0.5f, 0.5f) : new Vector2(0, 1);
        _panel.anchorMin = _panel.anchorMax = expanded ? new Vector2(0.5f, 0.5f) : new Vector2(0, 1);
        _panel.anchoredPosition = expanded ? Vector2.zero : new Vector2(20, -20);
        if (expanded)
        {
            RectTransform canvasRect = _canvas.transform as RectTransform;
            Vector2 available = canvasRect ? canvasRect.rect.size - new Vector2(40, 40) : _expandedSize;
            _panel.sizeDelta = new Vector2(Mathf.Max(1, Mathf.Min(_expandedSize.x, available.x)),
                Mathf.Max(1, Mathf.Min(_expandedSize.y, available.y)));
        }
        else _panel.sizeDelta = _compactSize;
        // C16：感應區跟隨左上角普通版位置；放大時仍保留原位置作為移入入口。
        if (_compactHitArea && _compactHitArea != _panel)
        {
            _compactHitArea.anchorMin = _compactHitArea.anchorMax = new Vector2(0, 1);
            _compactHitArea.pivot = new Vector2(0, 1);
            _compactHitArea.anchoredPosition = new Vector2(20, -20);
            _compactHitArea.sizeDelta = _compactSize;
        }
    }
    private static bool IsWindowOpen()
    {
        GameManager manager = GameManager.Instance;
        return manager != null && (manager.IsInterrupted || manager.State == GameState.Paused || manager.State == GameState.Ended);
    }
    private Vector2 Project(Vector3 position)
    {
        Vector3 local = Quaternion.Euler(0, -_player.eulerAngles.y, 0) * (position - _player.position);
        float range = _currentRange > 0f ? _currentRange : _rangeMeters;
        return new Vector2(local.x, local.z) / Mathf.Max(1, range);
    }
    /// <summary>吸菸室標記放在「看得到的模型」中心（舊的定位物件和新吸菸室模型有偏移）。</summary>
    private Vector3 RoomCenter(Transform room)
    {
        int id = room.GetInstanceID();
        if (_roomCenters.TryGetValue(id, out Vector3 cached)) return cached;
        bool found = false;
        Bounds bounds = new Bounds(room.position, Vector3.zero);
        foreach (Renderer r in room.GetComponentsInChildren<Renderer>())
        {
            if (!r.enabled || r is ParticleSystemRenderer) continue;
            if (!found) { bounds = r.bounds; found = true; }
            else bounds.Encapsulate(r.bounds);
        }
        Vector3 center = found ? bounds.center : room.position;
        _roomCenters[id] = center;
        return center;
    }
    private void Add(Object source, Vector3 position, string kind, string label, Color color, bool countsForZoom)
        => _entries.Add(new Entry { Source = source, Position = position, Kind = kind, Label = label, Color = color, CountsForZoom = countsForZoom });
    private void UpdateRange()
    {
        float farthest = 0f;
        bool any = false;
        foreach (Entry e in _entries)
        {
            if (!e.CountsForZoom) continue;
            Vector3 d = e.Position - _player.position; d.y = 0f;
            farthest = Mathf.Max(farthest, d.magnitude);
            any = true;
        }
        float target = any ? Mathf.Clamp(farthest * _rangePadding, _minRangeMeters, _maxRangeMeters)
                           : Mathf.Clamp(_rangeMeters, _minRangeMeters, _maxRangeMeters);
        if (_currentRange <= 0f) _currentRange = target;
        else _currentRange = Mathf.Lerp(_currentRange, target, 1f - Mathf.Exp(-_zoomLerpSpeed * Time.unscaledDeltaTime));
    }
    private Vector2 HalfPlot => _plot.rect.size * 0.5f - new Vector2(14, 14);
    private void RefreshMarkers()
    {
        if(_player&&_streetRect&&_streetData){Vector2 half=HalfPlot;_streetRect.sizeDelta=Vector2.Scale(_streetData.Size,half)/Mathf.Max(1,_rangeMeters);_streetRect.anchoredPosition=Vector2.Scale(Project(new Vector3(_streetData.Center.x,_player.position.y,_streetData.Center.y)),half);_streetRect.localRotation=Quaternion.Euler(0,0,_player.eulerAngles.y);}
        _seen.Clear();
        if (_player)
        {
            if (_playerMarker) { _playerMarker.anchoredPosition=Vector2.zero; var art=_playerMarker.GetComponent<Image>(); if(art){art.sprite=UArtTheme.Art("player");art.color=Color.white;} }
            if (_northMarker)
            {
                Vector3 north = Quaternion.Euler(0, -_player.eulerAngles.y, 0) * Vector3.forward;
                _northMarker.anchoredPosition = Vector2.Scale(new Vector2(north.x, north.z), HalfPlot * 0.90f);
            }
            // 2026-12-17（A 修改）：先收集標記 → 依要顯示的標記自動縮放 → 再畫（太遠的貼在邊緣）
            _entries.Clear();
            bool phase3 = PhaseManager.Instance != null && PhaseManager.Instance.CurrentPhase == GamePhase.Phase3;
            foreach (SmokeMonster monster in SmokeMonster.All)
                if (monster && monster.isActiveAndEnabled && !monster.IsDefeated)
                    Add(monster, monster.transform.position, "Monster", "M", new Color(0.8f, 0.2f, 0.25f), true);
            foreach (Transform room in _smokingRooms)
                if (room && room.gameObject.activeInHierarchy) Add(room, RoomCenter(room), "Room", "S", new Color(0.1f, 0.45f, 0.85f), phase3);
            TreasureChest chest = TreasureChest.Instance;
            if (chest && chest.isActiveAndEnabled && chest.IsRevealed)
                Add(chest, chest.transform.position, "Chest", chest.IsOpened ? "t" : "T", chest.IsOpened ? Color.gray : new Color(0.85f, 0.65f, 0.1f), !chest.IsOpened);
            foreach (SmokerNPC npc in SmokerNPC.All)
                if (npc && npc.isActiveAndEnabled && npc.IsVisible)
                    Add(npc, npc.transform.position, "Smoker", npc.IsSnuffed ? "n" : "N",
                        npc.IsSmoking ? new Color(1, 0.4f, 0.05f) : npc.IsSnuffed ? new Color(0.15f, 0.55f, 0.3f) : Color.gray, !npc.IsSnuffed);
            UpdateRange();
            foreach (Entry e in _entries) Show(e.Source, e.Position, e.Kind, e.Label, e.Color);
        }
        if (_playerMarker) _playerMarker.gameObject.SetActive(_player);
        if (_northMarker) _northMarker.gameObject.SetActive(_player);
        _removed.Clear();
        foreach (var pair in _markers)
            if (!_seen.Contains(pair.Key)) _removed.Add(pair.Key);
        foreach (int id in _removed)
        {
            Destroy(_markers[id].Rect.gameObject);
            _markers.Remove(id);
        }
    }
    private void Show(Object source, Vector3 position, string kind, string label, Color color)
    {
        int id = source.GetInstanceID();
        _seen.Add(id);
        if (!_markers.TryGetValue(id, out Marker marker))
        {
            RectTransform rect = Instantiate(_markerTemplate, _plot);
            rect.name = kind + "_" + id;
            marker = new Marker { Rect = rect, Image = rect.GetComponent<Image>(), Label = rect.GetComponentInChildren<TMP_Text>(true) };
            _markers.Add(id, marker);
        }
        Vector2 point = Project(position);
        // 2026-12-17（A 修改）：超出範圍的標記不隱藏，貼在地圖邊緣當方向指示
        if (point.sqrMagnitude > 0.85f * 0.85f) point = point.normalized * 0.85f;
        marker.Rect.gameObject.SetActive(true);
        marker.Rect.anchoredPosition = Vector2.Scale(point, HalfPlot);
        marker.Rect.localRotation = Quaternion.identity;marker.Rect.sizeDelta=new Vector2(_expanded?54:42,_expanded?54:42);
        if (marker.Image) { marker.Image.sprite=UArtTheme.Art(kind=="Monster"?"monster":kind=="Room"?"room":kind=="Chest"?"chest":label=="n"?"snuffed":"smoker"); marker.Image.color=Color.white; marker.Image.preserveAspect=true; }
        if (marker.Label) { marker.Label.text=label; marker.Label.enabled=!marker.Image||!marker.Image.sprite; }
        if (_playerMarker) _playerMarker.SetAsLastSibling();
    }
    private void OnDisable()
    {
        _expanded = false;
        if (_canvas && _panel) SetExpanded(false);
        foreach (Marker marker in _markers.Values)
            if (marker.Rect) Destroy(marker.Rect.gameObject);
        _markers.Clear();
    }
    private void OnValidate()
    {
        _rangeMeters = Mathf.Max(1, _rangeMeters);
        _minRangeMeters = Mathf.Max(1, _minRangeMeters);
        _maxRangeMeters = Mathf.Max(_minRangeMeters, _maxRangeMeters);
    }
}
