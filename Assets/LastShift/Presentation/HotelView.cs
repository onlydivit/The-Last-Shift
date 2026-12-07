using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace LastShift
{
    public sealed partial class HotelView : MonoBehaviour
    {
        private const float ShrinkDuration = 0.28f;
        private static readonly Color HotelGold = new Color(0.79f, 0.57f, 0.31f);
        private static readonly Color OldWood = new Color(0.21f, 0.13f, 0.13f);
        private static readonly Color Wine = new Color(0.34f, 0.12f, 0.15f);
        private static readonly Color Tile = new Color(0.30f, 0.27f, 0.24f);
        private static readonly Color Steel = new Color(0.17f, 0.25f, 0.25f);
        private static readonly Color Charcoal = new Color(0.095f, 0.107f, 0.135f);
        private static readonly Color Electric = new Color(0.54f, 0.80f, 0.77f);
        private static readonly Color Violet = new Color(0.66f, 0.45f, 0.88f);
        private static readonly Color Alarm = new Color(1f, 0.34f, 0.25f);
        private static readonly Color Paper = new Color(0.91f, 0.84f, 0.70f);
        private static readonly Color MutedText = new Color(0.67f, 0.64f, 0.61f);
        private static readonly Vector3 CameraOffset = new Vector3(-2.9f, 5.8f, -8.6f);
        private static readonly Color WallTeal = new Color32(56, 96, 94, 255);
        private static readonly Color LampCream = new Color32(255, 220, 153, 255);
        private readonly List<Vector3> _lampPositions = new List<Vector3>();
        private Texture2D _lampMap;

        private enum RoomTheme
        {
            Corridor, Lobby, Guest, Service, Maintenance, Dining, Kitchen,
            Laundry, Infirmary, Security, Archives, Lounge, Storage
        }

        private readonly Dictionary<uint, Material> _materials = new Dictionary<uint, Material>();
        private readonly Dictionary<int, Avatar> _avatars = new Dictionary<int, Avatar>();
        private readonly Dictionary<int, StationMarker> _stations = new Dictionary<int, StationMarker>();
        private readonly Dictionary<int, ClueMarker> _clues = new Dictionary<int, ClueMarker>();
        private readonly List<TextMesh> _labels = new List<TextMesh>();
        private readonly List<Mesh> _mergedMeshes = new List<Mesh>();
        private Transform _world;
        private Transform _hotel;
        private Transform _lair;
        private Transform _actors;
        private Font _font;
        private Shader _shader;
        private Mesh _box;
        private Mesh _oval;
        private Texture2D _sightMap;
        private readonly Color32[] _sightPixels = new Color32[256];
        private readonly List<TextMesh> _roomLabels = new List<TextMesh>();
        private int _sightFloor;
        private Vector2 _sightOrigin = Vector2.positiveInfinity;
        private MatchSnapshot _lastSnapshot;
        private Vector3 _cameraFocus;
        private Vector3 _cameraTarget;
        private int _snapshotVersion;
        private bool _haveFocus;
        private bool _inLair;
        private bool _duringDistraction;

        public Camera ViewCamera { get; private set; }

        private sealed class Avatar
        {
            public Transform Root;
            public Transform Body;
            public Transform Costume;
            public Transform LeftArm, RightArm, LeftLeg, RightLeg;
            public float Stride, Swing;
            public int CharacterId = -1, Uniform;
            public TextMesh Label;
            public GameObject SelectionRing;
            public Vector3 Target;
            public int Seen;
            public bool Initialized;
            public float ShrinkStarted = -1f;
        }

        private sealed class StationMarker
        {
            public Transform Root;
            public TextMesh Label;
            public MeshRenderer Indicator;
            public Color Color;
            public StationKind Kind;
            public int Seen;
            public bool Active;
        }

        private sealed class ClueMarker
        {
            public Transform Root;
            public Transform Pulse;
            public TextMesh Label;
            public MeshRenderer Glint;
            public float Born;
            public int Seen;
        }

        public void Initialize()
        {
            if (ViewCamera != null)
                return;

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _shader = Resources.Load<Shader>("HotelColor");
            if (_shader == null)
                _shader = Shader.Find("Unlit/Color");
            _box = MakeBox();
            _oval = MakeOval();
            _sightMap = new Texture2D(_sightPixels.Length, 1, TextureFormat.RGBA32, false, true)
                { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Point };
            Shader.SetGlobalTexture("_ShiftSightMap", _sightMap);
            Shader.SetGlobalVector("_ShiftSight", Vector4.zero);

            var cameraObject = Group("Hotel camera", transform);
            ViewCamera = cameraObject.gameObject.AddComponent<Camera>();
            ViewCamera.orthographic = false;
            ViewCamera.clearFlags = CameraClearFlags.SolidColor;
            ViewCamera.backgroundColor = new Color(0.032f, 0.036f, 0.054f);
            ViewCamera.nearClipPlane = 0.1f;
            ViewCamera.farClipPlane = 65f;
            ViewCamera.allowHDR = false;
            SetCamera();

            _world = Group("Hotel view", transform);
            _hotel = Group("Hotel floor", _world);
            _lair = Group("Underground lair", _world);
            _actors = Group("Employee figures", _world);
            BuildHotel();
            BakeLampMap();
            _lair.gameObject.SetActive(false);
        }

        public void Show(bool visible)
        {
            Initialize();
            _world.gameObject.SetActive(visible);
            if (!visible)
                _haveFocus = false;
        }

        public void Render(MatchSnapshot snapshot)
        {
            Initialize();
            if (ReferenceEquals(snapshot, _lastSnapshot))
                return;
            if (snapshot?.Tower?.Floor != _lastSnapshot?.Tower?.Floor)
                _haveFocus = false;
            _lastSnapshot = snapshot;
            if (snapshot == null)
            {
                ResetMatchView();
                return;
            }

            _snapshotVersion++;
            PlayerView observer = System.Array.Find(snapshot.Players, p => p.Id == snapshot.MyId);
            bool seeing = observer != null && observer.Visible;
            float elevation = snapshot.Tower == null ? 0 : snapshot.Tower.Floor*4;
            if(snapshot.Tower!=null){ShowDeck(snapshot.Tower.Floor,seeing); UpdateSight(seeing?new Vector2(observer.X,observer.Z):Vector2.positiveInfinity);}
            else UpdateSight(seeing ? new Vector2(observer.X, observer.Z) : Vector2.positiveInfinity);
            foreach (var label in _roomLabels)
                label.gameObject.SetActive(seeing && HotelLayout.CanSee(observer.X, observer.Z,
                    label.transform.position.x, label.transform.position.z));
            _duringDistraction = snapshot.DistractionRemaining > 0;
            foreach (var player in snapshot.Players)
            {
                if (player.Id == snapshot.MyId && player.Visible && player.State != PlayerState.Pocketed)
                    FocusOn(new Vector3(player.X, elevation, player.Z));
            }

            foreach (var player in snapshot.Players)
            {
                if (!player.Visible || player.State == PlayerState.Pocketed || (snapshot.Tower==null && HotelLayout.IsLair(player.X, player.Z) != _inLair))
                    continue;

                if (!_avatars.TryGetValue(player.Id, out var avatar))
                {
                    avatar = BuildAvatar(player.Id);
                    _avatars.Add(player.Id, avatar);
                }

                DressAvatar(avatar, player.CharacterId, player.Uniform);
                avatar.Seen = _snapshotVersion;
                avatar.Target = new Vector3(player.X, elevation+.035f, player.Z);
                var justAppeared = !avatar.Root.gameObject.activeSelf || !avatar.Initialized;
                if (justAppeared)
                    avatar.Body.localRotation = Quaternion.Euler(0, 190f + (player.Id % 4) * 8f, 0);
                if (justAppeared || (avatar.Root.position - avatar.Target).sqrMagnitude > 9f)
                    avatar.Root.position = avatar.Target;
                avatar.Initialized = true;
                avatar.ShrinkStarted = -1f;
                avatar.Body.localScale = Vector3.one;
                avatar.Root.gameObject.SetActive(true);
                avatar.Label.gameObject.SetActive(true);
                avatar.Label.text = snapshot.Tower!=null && System.Array.IndexOf(snapshot.Tower.VisibleVents,player.Id)>=0 ? player.Name+" · vent" : player.Name;
                avatar.Label.color = player.Restricted ? Alarm : Paper;
                avatar.SelectionRing.SetActive(player.Id == snapshot.MyId);
            }

            foreach (var entry in _avatars)
            {
                Avatar avatar = entry.Value;
                if (avatar.Seen == _snapshotVersion || !avatar.Root.gameObject.activeSelf)
                    continue;
                if (avatar.ShrinkStarted >= 0f)
                    continue;
                if (!_inLair && VanishedNearNewClue(snapshot, entry.Key, avatar.Target))
                {
                    avatar.ShrinkStarted = Time.unscaledTime;
                    avatar.Label.gameObject.SetActive(false);
                    avatar.SelectionRing.SetActive(false);
                }
                else
                    avatar.Root.gameObject.SetActive(false);
            }

            foreach (var station in snapshot.Stations)
            {
                if (!_stations.TryGetValue(station.Id, out var marker))
                    continue;

                marker.Seen = _snapshotVersion;
                marker.Active = station.Active;
                var position = marker.Root.position;
                marker.Root.gameObject.SetActive(seeing && HotelLayout.CanSee(observer.X, observer.Z, position.x, position.z));
                if (marker.Kind == StationKind.Entrance)
                    marker.Label.text = station.Active ? "Lair stair · open" : "Lair stair · locked";
                marker.Label.color = marker.Active ? Paper : MutedText;
                marker.Indicator.sharedMaterial = MaterialFor(marker.Active ? marker.Color : Steel, marker.Active);
            }

            foreach (var marker in _stations.Values)
            {
                if (marker.Seen != _snapshotVersion)
                    marker.Root.gameObject.SetActive(false);
            }

            foreach (var belonging in snapshot.Belongings)
            {
                if (HotelLayout.IsLair(belonging.X, belonging.Z) != _inLair)
                    continue;

                if (!_clues.TryGetValue(belonging.Id, out var clue))
                {
                    clue = BuildClue(belonging.Id, belonging.X, belonging.Z);
                    _clues.Add(belonging.Id, clue);
                }

                clue.Seen = _snapshotVersion;
                clue.Root.position = new Vector3(belonging.X, elevation+.06f, belonging.Z);
                if (float.IsNegativeInfinity(clue.Born))
                {
                    clue.Born = Time.unscaledTime;
                    clue.Pulse.localScale = Vector3.one;
                    clue.Pulse.gameObject.SetActive(true);
                }
                clue.Root.gameObject.SetActive(true);
                clue.Label.text = belonging.Inspected ? "Logged clue" : "Dropped belonging";
                clue.Label.color = belonging.Inspected ? MutedText : Paper;
                clue.Glint.sharedMaterial = MaterialFor(belonging.Inspected ? Tile : HotelGold, !belonging.Inspected);
            }

            foreach (var clue in _clues.Values)
            {
                if (clue.Seen != _snapshotVersion)
                    clue.Root.gameObject.SetActive(false);
            }
        }

        private bool VanishedNearNewClue(MatchSnapshot snapshot, int playerId, Vector3 lastPosition)
        {
            foreach (var player in snapshot.Players)
                if (player.Id == playerId && player.Id == snapshot.MyId && player.State == PlayerState.Pocketed)
                    return true;

            foreach (var clue in snapshot.Belongings)
            {
                var distance = new Vector2(clue.X - lastPosition.x, clue.Z - lastPosition.z);
                if (!_clues.ContainsKey(clue.Id) && distance.sqrMagnitude <= 1.44f)
                    return true;
            }
            return false;
        }

        private void ResetMatchView()
        {
            if(decks!=null)foreach(var deck in decks)deck.gameObject.SetActive(false);
            _hotel.gameObject.SetActive(true);
            _sightOrigin = Vector2.positiveInfinity;
            Shader.SetGlobalVector("_ShiftSight", Vector4.zero);
            foreach (var label in _roomLabels) label.gameObject.SetActive(true);
            _haveFocus = false;
            FocusOn(Vector3.zero);
            _haveFocus = false;
            _duringDistraction = false;
            foreach (var avatar in _avatars.Values)
                avatar.Root.gameObject.SetActive(false);
            foreach (var station in _stations.Values)
                station.Root.gameObject.SetActive(false);
            foreach (var clue in _clues.Values)
            {
                clue.Root.gameObject.SetActive(false);
                clue.Born = float.NegativeInfinity;
            }
        }

        private bool stagingOpening;
        private const int OpeningCastSize = 4;
        private Transform openingBadge;

        public void StageOpening(float time)
        {
            stagingOpening = true;
            int shot = Mathf.Min(4, (int)(time / 6));
            float beat = time % 6 / 6;
            var center = shot == 4 ? new Vector3(21, 0, -5) :
                shot == 3 ? new Vector3(9, 0, -5) : new Vector3(-6, 0, 0);
            FocusOn(center + new Vector3(beat - .5f, 0, 0));
            for (int i = 0; i < OpeningCastSize; i++)
            {
                if (!_avatars.TryGetValue(i + 1, out var actor))
                    _avatars[i + 1] = actor = BuildAvatar(i + 1);
                actor.Root.gameObject.SetActive(shot == 4 ? i == 1 : i != 1 || shot < 2);
                DressAvatar(actor, i);
                actor.Label.text = CharacterCast.Name(i);
                actor.Label.gameObject.SetActive(true);
                actor.SelectionRing.SetActive(false);
                var start = new Vector3((i - 1.5f) * 1.15f, .035f, i % 2 * .4f);
                if (shot == 2 && i == 2) start.x = Mathf.Lerp(2.5f, -.6f, beat);
                if (shot == 3 && i == 3) start.z += beat * 4;
                if (shot == 4) start = Vector3.up * .035f;
                actor.Target = center + start + Vector3.forward * (shot == 0 ? beat : 0);
                actor.Root.position = actor.Target;
                actor.Body.localRotation = Quaternion.Euler(0, 190 + i * 19, 0);
                float scale = shot == 4 ? Mathf.SmoothStep(.08f, 1, Mathf.Min(1, beat * 2)) :
                    i == 1 && shot == 1 ? 1 - Mathf.SmoothStep(0, .94f, beat) : 1;
                actor.Body.localScale = Vector3.one * scale;
            }
            if (!openingBadge)
                openingBadge = Block(_world, "Ellis badge", Vector3.zero, new Vector3(.35f,.05f,.22f), HotelGold,true).transform;
            openingBadge.position = new Vector3(-6.6f,.05f,.4f);
            openingBadge.gameObject.SetActive(shot == 2);
        }

        public void EndOpening()
        {
            if (!stagingOpening) return;
            stagingOpening = false;
            if (openingBadge) openingBadge.gameObject.SetActive(false);
            ResetMatchView();
        }

        private void FocusOn(Vector3 target)
        {
            _cameraTarget = target;
            var inLair = HotelLayout.IsLair(target.x, target.z);
            if (!_haveFocus || inLair != _inLair)
            {
                _cameraFocus = target;
                _haveFocus = true;
            }

            if (inLair == _inLair)
                return;

            _inLair = inLair;
            _hotel.gameObject.SetActive(!inLair);
            _lair.gameObject.SetActive(inLair);
        }

        private void UpdateSight(Vector2 origin)
        {
            if (float.IsInfinity(origin.x))
            {
                Shader.SetGlobalVector("_ShiftSight", new Vector4(0, 0, 0, -1));
                _sightOrigin = origin;
                return;
            }
            int floor = _lastSnapshot?.Tower?.Floor ?? 0;
            if (origin == _sightOrigin && floor == _sightFloor) return;
            _sightFloor = floor;
            _sightOrigin = origin;
            for (int i = 0; i < _sightPixels.Length; i++)
            {
                float angle = (i + 0.5f) * (2f * Mathf.PI / _sightPixels.Length);
                float dx=Mathf.Cos(angle), dz=Mathf.Sin(angle);
                float limit = HotelLayout.SightDistance(origin.x, origin.y, dx, dz);
                if(_lastSnapshot?.Tower!=null){ for(limit=0;limit<HotelLayout.SightRadius;limit+=.12f) if(!TowerMap.Walk(origin.x+dx*limit,origin.y+dz*limit,_lastSnapshot.Tower.Floor))break; limit=Mathf.Min(limit,HotelLayout.SightRadius); }
                _sightPixels[i] = new Color32((byte)Mathf.RoundToInt(255f * limit / HotelLayout.SightRadius), 0, 0, 255);
            }
            _sightMap.SetPixels32(_sightPixels);
            _sightMap.Apply(false, false);
            Shader.SetGlobalVector("_ShiftSight", new Vector4(origin.x, origin.y, 0, HotelLayout.SightRadius));
        }

        private void LateUpdate()
        {
            if (ViewCamera == null || !_world.gameObject.activeSelf)
                return;

            var moveBlend = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 15f);
            var cameraBlend = 1f - Mathf.Exp(-Time.unscaledDeltaTime * 7f);
            _cameraFocus = Vector3.Lerp(_cameraFocus, _cameraTarget, cameraBlend);
            SetCamera();

            foreach (var avatar in _avatars.Values)
            {
                if (!avatar.Root.gameObject.activeInHierarchy)
                    continue;
                if (avatar.ShrinkStarted >= 0f)
                {
                    float elapsed = Time.unscaledTime - avatar.ShrinkStarted;
                    if (elapsed >= ShrinkDuration)
                        avatar.Root.gameObject.SetActive(false);
                    else
                        avatar.Body.localScale = Vector3.one * Mathf.SmoothStep(1f, 0.08f, elapsed / ShrinkDuration);
                    continue;
                }

                var start = avatar.Root.position;
                var movement = Vector3.ProjectOnPlane(avatar.Target - start,Vector3.up);
                avatar.Root.position = Vector3.Lerp(avatar.Root.position, avatar.Target, moveBlend);
                float distance = Vector3.ProjectOnPlane(avatar.Root.position-start,Vector3.up).magnitude;
                float speed = distance/Mathf.Max(.001f,Time.unscaledDeltaTime);
                bool walking = speed>.055f;
                avatar.Swing = Mathf.Lerp(avatar.Swing, Mathf.Clamp01(speed/3.4f), moveBlend);
                avatar.Stride += distance * (2f*Mathf.PI/2.05f);
                float swing = Mathf.Sin(avatar.Stride) * avatar.Swing;
                if (avatar.LeftArm != null)
                {
                    avatar.LeftArm.localRotation = Quaternion.Euler(swing * 19, 0, 0);
                    avatar.RightArm.localRotation = Quaternion.Euler(-swing * 19, 0, 0);
                    avatar.LeftLeg.localRotation = Quaternion.Euler(-swing * 21, 0, 0);
                    avatar.RightLeg.localRotation = Quaternion.Euler(swing * 21, 0, 0);
                }
                if (walking)
                {
                    var direction = Quaternion.LookRotation(movement.normalized, Vector3.up);
                    avatar.Body.rotation = Quaternion.Slerp(avatar.Body.rotation, direction, moveBlend);
                    var bob = 0.028f * Mathf.Abs(Mathf.Cos(avatar.Stride)) * avatar.Swing;
                    avatar.Body.localPosition = Vector3.up * bob;
                }
                else
                    avatar.Body.localPosition = Vector3.Lerp(avatar.Body.localPosition, Vector3.zero, moveBlend);
            }

            var blink = Mathf.Repeat(Time.unscaledTime * 2.1f, 1f) < 0.62f;
            foreach (var station in _stations.Values)
            {
                if (station.Kind == StationKind.Emergency)
                    station.Indicator.enabled = !_duringDistraction || !station.Active || blink;
            }

            foreach (var clue in _clues.Values)
            {
                var age = Time.unscaledTime - clue.Born;
                if (!clue.Pulse.gameObject.activeSelf)
                    continue;
                if (age > 0.55f)
                    clue.Pulse.gameObject.SetActive(false);
                else
                    clue.Pulse.localScale = Vector3.one * Mathf.Lerp(1f, 2.3f, age / 0.55f);
            }

            foreach (var label in _labels)
            {
                if (label.gameObject.activeInHierarchy)
                    label.transform.rotation = ViewCamera.transform.rotation;
            }
        }

        private void SetCamera()
        {
            var cameraTransform = ViewCamera.transform;
            float distance = stagingOpening ? .76f : _inLair ? .82f : 1f;
            cameraTransform.position = _cameraFocus + Vector3.up * .72f + CameraOffset * distance;
            cameraTransform.rotation = Quaternion.LookRotation(-CameraOffset, Vector3.up);
            ViewCamera.fieldOfView = Camera.HorizontalToVerticalFieldOfView(59f, Mathf.Min(1.7f, Mathf.Max(.7f, ViewCamera.aspect)));
        }

        private void BuildHotel()
        {
            foreach (var room in HotelLayout.Rooms)
                BuildRoom(room);

            foreach (var wall in HotelLayout.Walls)
            {
                var isLair = HotelLayout.IsLair(wall.X, wall.Z);
                var zone = isLair ? _lair : _hotel;
                var height = isLair ? 0.92f : 0.62f;
                var color = isLair ? Charcoal : OldWood;
                var position = new Vector3(wall.X, height * 0.5f, wall.Z);
                Block(zone, "Wall", position, new Vector3(wall.Width, height, wall.Depth), color);
                position.y = height;
                Block(zone, "Wall cap", position, new Vector3(wall.Width + 0.035f, 0.075f, wall.Depth + 0.035f), Tile);
                // Taller back walls frame the room; the near walls remain cut away.
                if (wall.Width > wall.Depth && (wall.Z == 22 || wall.Z == 16 || (isLair && wall.Z == -1)))
                {
                    Block(zone, "Paneled back wall", new Vector3(wall.X, 1.50f, wall.Z),
                        new Vector3(wall.Width, 1.82f, wall.Depth), isLair ? Steel : WallTeal);
                    Block(zone, "Picture rail", new Vector3(wall.X, 2.35f, wall.Z),
                        new Vector3(wall.Width, .08f, wall.Depth + .06f), HotelGold);
                }
            }

            DecorateHotel();
            DecorateLair();
            MergeBlocks(_hotel);
            MergeBlocks(_lair);

            foreach (var station in HotelLayout.Stations)
                _stations.Add(station.Id, BuildStation(station));
        }

        private void BuildRoom(RoomDefinition room)
        {
            var isLair = HotelLayout.IsLair(room.X, room.Z);
            var zone = isLair ? _lair : _hotel;
            var floor = Group(room.Name, zone, new Vector3(room.X, 0f, room.Z));
            var primary = FloorColor(room);
            Block(floor, "Floor base", new Vector3(0f, -0.28f, 0f),
                new Vector3(room.Width, 0.4f, room.Depth), Charcoal);
            Block(floor, "Floor", new Vector3(0f, -0.08f, 0f),
                new Vector3(room.Width - 0.03f, 0.16f, room.Depth - 0.03f), primary);

            var columns = Mathf.CeilToInt(room.Width / 1.5f);
            var rows = Mathf.CeilToInt(room.Depth / 1.5f);
            var stepX = room.Width / columns;
            var stepZ = room.Depth / rows;
            var accent = Color.Lerp(primary, isLair ? Violet : Tile, 0.14f);
            for (var row = 0; row < rows; row++)
            {
                for (var col = row % 2; col < columns; col += 2)
                {
                    var x = -room.Width * 0.5f + stepX * (col + 0.5f);
                    var z = -room.Depth * 0.5f + stepZ * (row + 0.5f);
                    Block(floor, "Inset tile", new Vector3(x, 0.003f, z),
                        new Vector3(stepX - 0.038f, 0.009f, stepZ - 0.038f), accent);
                }
            }

            if (isLair)
                return;

            var labelSize = Mathf.Min(0.19f, room.Width / Mathf.Max(1f, room.Name.Length) * 0.62f);
            var labelZ = ThemeFor(room) == RoomTheme.Corridor ? room.Depth * 0.5f - 0.53f : -room.Depth * 0.5f + 1.18f;
            var label = Label(floor, room.Name.ToUpperInvariant(), new Vector3(0f, 0.045f, labelZ),
                Color.Lerp(primary, Paper, 0.72f), labelSize, false);
            label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            _roomLabels.Add(label);
        }

        private static Color FloorColor(RoomDefinition room)
        {
            if (HotelLayout.IsLair(room.X, room.Z))
                return new Color(0.155f, 0.134f, 0.194f);
            switch (ThemeFor(room))
            {
                case RoomTheme.Lobby: return new Color(.52f, .37f, .29f);
                case RoomTheme.Guest: return new Color(0.29f, 0.19f, 0.24f);
                case RoomTheme.Service: return new Color(0.25f, 0.27f, 0.22f);
                case RoomTheme.Maintenance: return new Color(.22f, .36f, .35f);
                case RoomTheme.Dining: return new Color(0.35f, 0.24f, 0.20f);
                case RoomTheme.Kitchen: return new Color(0.33f, 0.36f, 0.33f);
                case RoomTheme.Laundry: return new Color(0.21f, 0.34f, 0.35f);
                case RoomTheme.Infirmary: return new Color(0.33f, 0.37f, 0.32f);
                case RoomTheme.Security: return new Color(0.18f, 0.25f, 0.34f);
                case RoomTheme.Archives: return new Color(0.29f, 0.25f, 0.17f);
                case RoomTheme.Lounge: return new Color(0.32f, 0.17f, 0.22f);
                case RoomTheme.Storage: return new Color(0.25f, 0.25f, 0.29f);
                default: return new Color(0.25f, 0.197f, 0.19f);
            }
        }

        private static RoomTheme ThemeFor(RoomDefinition room)
        {
            var name = room.Name.ToLowerInvariant();
            if (name.Contains("corridor") || name.Contains("hallway")) return RoomTheme.Corridor;
            if (name.Contains("lobby") || name.Contains("reception")) return RoomTheme.Lobby;
            if (name.Contains("guest") || name.Contains("suite")) return RoomTheme.Guest;
            if (name.Contains("maintenance") || name.Contains("boiler")) return RoomTheme.Maintenance;
            if (name.Contains("dining") || name.Contains("restaurant")) return RoomTheme.Dining;
            if (name.Contains("kitchen")) return RoomTheme.Kitchen;
            if (name.Contains("laundry")) return RoomTheme.Laundry;
            if (name.Contains("infirmary") || name.Contains("clinic")) return RoomTheme.Infirmary;
            if (name.Contains("security")) return RoomTheme.Security;
            if (name.Contains("archive") || name.Contains("library")) return RoomTheme.Archives;
            if (name.Contains("lounge") || name.Contains("bar")) return RoomTheme.Lounge;
            if (name.Contains("storage") || name.Contains("stockroom")) return RoomTheme.Storage;
            return RoomTheme.Service;
        }

        private void DecorateHotel()
        {
            foreach (var room in HotelLayout.Rooms)
            {
                if (HotelLayout.IsLair(room.X, room.Z))
                    continue;
                var decor = Group(room.Name + " furnishings", _hotel, new Vector3(room.X, 0f, room.Z));
                var theme = ThemeFor(room);
                if (theme == RoomTheme.Corridor)
                {
                    var runner = Group("Corridor runner", decor);
                    if (room.Depth > room.Width)
                        runner.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    var length = Mathf.Max(room.Width, room.Depth) - 0.65f;
                    Block(runner, "Hall runner", new Vector3(0f, 0.018f, 0f),
                        new Vector3(length, 0.017f, 0.92f), Wine);
                    Block(runner, "Runner piping", new Vector3(0f, 0.029f, -0.43f),
                        new Vector3(length, 0.013f, 0.032f), HotelGold);
                    Block(runner, "Runner piping", new Vector3(0f, 0.029f, 0.43f),
                        new Vector3(length, 0.013f, 0.032f), HotelGold);
                    for (float x = -length * .5f + .7f; x < length * .5f - .4f; x += 1.25f)
                    {
                        var motif = Block(runner, "Woven lozenge", new Vector3(x, .032f, 0),
                            new Vector3(.42f, .012f, .42f), new Color32(163, 91, 64, 255));
                        motif.transform.localRotation = Quaternion.Euler(0, 45, 0);
                        var inset = Block(runner, "Lozenge center", new Vector3(x, .04f, 0),
                            new Vector3(.27f, .01f, .27f), Wine);
                        inset.transform.localRotation = motif.transform.localRotation;
                    }
                    if (room.Name == "Staff Corridor")
                    {
                        for (int door = 0; door < 3; door++)
                        {
                            var panel = Group("Numbered guest door", decor, new Vector3(-15 + door * 12, 0, 1.98f));
                            Block(panel, "Wall panel", Vector3.up * 1.12f, new Vector3(2.55f, 2.24f, .16f), WallTeal);
                            Block(panel, "Door casing", new Vector3(-.15f, 1.02f, -.11f), new Vector3(1.05f, 2.04f, .12f), HotelGold);
                            Block(panel, "Door leaf", new Vector3(-.15f, .99f, -.18f), new Vector3(.94f, 1.98f, .08f), OldWood);
                            Block(panel, "Lower door moulding", new Vector3(-.15f,.46f,-.23f), new Vector3(.67f,.56f,.035f), Tile);
                            Block(panel, "Recessed lower panel", new Vector3(-.15f,.46f,-.255f), new Vector3(.60f,.49f,.022f), OldWood);
                            Block(panel, "Knob backplate", new Vector3(.16f,.90f,-.235f), new Vector3(.13f,.27f,.035f), HotelGold);
                            var number = Label(panel, (201 + door).ToString(), new Vector3(-.15f, 1.64f, -.23f), LampCream, .2f, false);
                            number.transform.localRotation = Quaternion.identity;
                            Ellipsoid(panel, "Brass peephole", new Vector3(-.15f, 1.31f, -.24f), new Vector3(.13f,.13f,.06f), HotelGold);
                            if (door == 1)
                            {
                                Ellipsoid(panel, "Eye surround", new Vector3(-.15f,1.31f,-.27f), new Vector3(.30f,.24f,.10f), Wine);
                                Ellipsoid(panel, "Porcelain eye", new Vector3(-.15f,1.31f,-.31f), new Vector3(.23f,.16f,.10f), Paper);
                                Ellipsoid(panel, "Glass pupil", new Vector3(-.17f,1.31f,-.365f), new Vector3(.085f,.11f,.035f), Charcoal);
                            }
                            Ellipsoid(panel, "Door knob", new Vector3(.16f, .92f, -.26f), Vector3.one * .12f, HotelGold);
                            DecorativeSconce(panel, new Vector3(.88f, 1.62f, -.12f), LampCream);
                        }
                    }
                    continue;
                }
                if (room.Z < 0)
                    decor.localRotation = Quaternion.Euler(0f, 180f, 0f);
                DecorateRoom(decor, room, theme);
            }
        }

        private void DecorateRoom(Transform decor, RoomDefinition room, RoomTheme theme)
        {
            var back = room.Depth * 0.5f - 0.47f;
            var left = -room.Width * 0.5f + 0.8f;
            var right = -left;
            var width = Mathf.Min(room.Width - 1.5f, 3.2f);
            DecorativeSconce(decor, new Vector3(left, 0.72f, back), HotelGold);
            DecorativeSconce(decor, new Vector3(right, 0.72f, back), HotelGold);
            var furniture = Group("Perimeter furniture", decor, new Vector3(-room.Width * 0.25f, 0f, 0f));

            switch (theme)
            {
                case RoomTheme.Lobby:
                    Rug(decor, room.Width - 1.4f, room.Depth - 1.7f, Wine, HotelGold);
                    Block(furniture, "Brass luggage rail", new Vector3(0f, 0.55f, back),
                        new Vector3(width, 0.13f, 0.24f), HotelGold);
                    Block(furniture, "Porter's trunk", new Vector3(0f, 0.25f, back),
                        new Vector3(0.92f, 0.45f, 0.48f), OldWood);
                    break;
                case RoomTheme.Guest:
                    Block(furniture, "Guest bed base", new Vector3(0f, 0.24f, back - 0.26f),
                        new Vector3(1.9f, 0.44f, 0.93f), OldWood);
                    Block(furniture, "Guest bed cover", new Vector3(0f, 0.48f, back - 0.30f),
                        new Vector3(1.85f, 0.12f, 0.89f), Wine);
                    Block(furniture, "Pillow", new Vector3(-0.61f, 0.57f, back - 0.30f),
                        new Vector3(0.44f, 0.12f, 0.76f), Paper);
                    break;
                case RoomTheme.Service:
                    Counter(furniture, "Linen counter", width, back, OldWood);
                    for (var stack = 0; stack < 3; stack++)
                    {
                        Block(furniture, "Folded linen", new Vector3(-0.56f + stack * 0.56f, 0.76f, back),
                            new Vector3(0.42f, 0.19f, 0.34f), Paper);
                    }
                    break;
                case RoomTheme.Maintenance:
                    Counter(furniture, "Pipework plinth", width, back, Steel);
                    Block(furniture, "Boiler pipe", new Vector3(0f, 0.9f, back),
                        new Vector3(width - 0.3f, 0.20f, 0.24f), Electric);
                    Block(furniture, "Valve", new Vector3(0f, 0.91f, back - 0.18f),
                        new Vector3(0.32f, 0.32f, 0.09f), Alarm);
                    break;
                case RoomTheme.Dining:
                    Counter(furniture, "Dining sideboard", width, back, OldWood);
                    Block(furniture, "Table linen", new Vector3(0f, 0.72f, back),
                        new Vector3(width - 0.1f, 0.045f, 0.58f), Paper);
                    for (var setting = -1; setting <= 1; setting++)
                    {
                        Ring(furniture, "Place setting", new Vector3(setting * 0.66f, 0.75f, back),
                            0.15f, 0.045f, HotelGold, 8);
                    }
                    break;
                case RoomTheme.Kitchen:
                    Counter(furniture, "Stainless range", width, back, Steel);
                    for (var burner = -1; burner <= 1; burner++)
                    {
                        Ring(furniture, "Range burner", new Vector3(burner * 0.65f, 0.73f, back),
                            0.17f, 0.055f, Charcoal, 8);
                    }
                    break;
                case RoomTheme.Laundry:
                    for (var washer = -1; washer <= 1; washer++)
                    {
                        var x = washer * 0.76f;
                        Block(furniture, "Washing machine", new Vector3(x, 0.39f, back),
                            new Vector3(0.67f, 0.78f, 0.56f), MutedText);
                        Block(furniture, "Washer glass", new Vector3(x, 0.37f, back - 0.29f),
                            new Vector3(0.38f, 0.35f, 0.035f), Steel);
                        Block(furniture, "Washer dial", new Vector3(x + 0.20f, 0.68f, back - 0.29f),
                            new Vector3(0.08f, 0.08f, 0.05f), Electric, true);
                    }
                    break;
                case RoomTheme.Infirmary:
                    Counter(furniture, "Medical cot", width, back, Paper);
                    Block(furniture, "Medical pillow", new Vector3(-0.75f, 0.77f, back),
                        new Vector3(0.50f, 0.14f, 0.50f), Paper);
                    Block(decor, "Medical cross horizontal", new Vector3(0f, 0.036f, -0.92f),
                        new Vector3(1.0f, 0.025f, 0.28f), Color.Lerp(Alarm, Paper, 0.2f));
                    Block(decor, "Medical cross vertical", new Vector3(0f, 0.038f, -0.92f),
                        new Vector3(0.28f, 0.025f, 1.0f), Color.Lerp(Alarm, Paper, 0.2f));
                    break;
                case RoomTheme.Security:
                    EvidenceBoard(furniture, new Vector3(0, 1.47f, back + .17f));
                    Counter(furniture, "Security desk", width, back, OldWood);
                    for (var monitor = -1; monitor <= 1; monitor++)
                    {
                        Block(furniture, "Camera monitor", new Vector3(monitor * 0.72f, 0.94f, back),
                            new Vector3(0.56f, 0.40f, 0.16f), Charcoal);
                        Block(furniture, "Camera feed", new Vector3(monitor * 0.72f, 0.94f, back - 0.09f),
                            new Vector3(0.45f, 0.28f, 0.02f), Electric, true);
                    }
                    break;
                case RoomTheme.Archives:
                    Counter(furniture, "Archive shelf", width, back, OldWood);
                    for (var volume = 0; volume < 9; volume++)
                    {
                        Block(furniture, "Ledger", new Vector3(-width * 0.4f + volume * width * 0.1f, 0.89f, back),
                            new Vector3(0.15f, 0.34f + volume % 3 * 0.04f, 0.36f),
                            volume % 2 == 0 ? Wine : HotelGold);
                    }
                    break;
                case RoomTheme.Lounge:
                    Rug(decor, room.Width - 1.3f, room.Depth - 1.7f, OldWood, Wine);
                    Block(furniture, "Lounge sofa seat", new Vector3(0f, 0.27f, back - 0.15f),
                        new Vector3(width, 0.45f, 0.68f), Wine);
                    Block(furniture, "Lounge sofa back", new Vector3(0f, 0.59f, back + 0.11f),
                        new Vector3(width, 0.49f, 0.18f), Wine);
                    break;
                case RoomTheme.Storage:
                    for (var crate = -1; crate <= 1; crate++)
                    {
                        var x = crate * 0.76f;
                        Block(furniture, "Supply crate", new Vector3(x, 0.29f, back),
                            new Vector3(0.66f, 0.56f, 0.58f), OldWood);
                        Block(furniture, "Crate strap", new Vector3(x, 0.30f, back - 0.3f),
                            new Vector3(0.07f, 0.56f, 0.02f), HotelGold);
                        Block(furniture, "Crate marking", new Vector3(x, 0.59f, back),
                            new Vector3(0.24f, 0.025f, 0.27f), Paper);
                    }
                    break;
            }
        }

        private void Counter(Transform parent, string name, float width, float z, Color color)
        {
            Block(parent, name, new Vector3(0f, 0.34f, z),
                new Vector3(width, 0.68f, 0.58f), color);
            Block(parent, name + " top", new Vector3(0f, 0.70f, z),
                new Vector3(width + 0.08f, 0.065f, 0.64f), Color.Lerp(color, Paper, 0.22f));
        }

        private void Rug(Transform parent, float width, float depth, Color field, Color border)
        {
            Block(parent, "Rug border", new Vector3(0f, 0.021f, 0f),
                new Vector3(width, 0.019f, depth), border);
            Block(parent, "Rug field", new Vector3(0f, 0.033f, 0f),
                new Vector3(width - 0.18f, 0.018f, depth - 0.18f), field);
        }

        private void DecorateLair()
        {
            var ritual = HotelLayout.FindStation(HotelLayout.RitualId);
            var center = new Vector3(ritual.X, 0.016f, ritual.Z);
            Ring(_lair, "Ritual circle", center, 1.6f, 0.075f, Violet, 16);
            Ring(_lair, "Inner circle", center + Vector3.up * 0.01f, 1.32f, 0.027f, MutedText, 16);
            for (var i = 0; i < 6; i++)
            {
                var angle = Mathf.PI * 2 * i / 6f;
                var point = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * 1.65f;
                Block(_lair, "Candle", point + Vector3.up * 0.15f,
                    new Vector3(0.10f, 0.30f, 0.10f), Paper);
                Block(_lair, "Candlelight", point + Vector3.up * 0.36f,
                    new Vector3(0.073f, 0.13f, 0.073f), Violet, true);
            }
            foreach (var room in HotelLayout.Rooms)
            {
                if (!HotelLayout.IsLair(room.X, room.Z))
                    continue;
                var xOffset = room.Width * 0.5f - 0.5f;
                var zOffset = room.Depth * 0.5f - 0.7f;
                DecorativeSconce(_lair, new Vector3(room.X - xOffset, 0.62f, room.Z - zOffset), Violet);
                DecorativeSconce(_lair, new Vector3(room.X - xOffset, 0.62f, room.Z + zOffset), Violet);
                DecorativeSconce(_lair, new Vector3(room.X + xOffset, 0.62f, room.Z - zOffset), Violet);
                DecorativeSconce(_lair, new Vector3(room.X + xOffset, 0.62f, room.Z + zOffset), Violet);
            }
        }

        private void DecorativeSconce(Transform parent, Vector3 position, Color color)
        {
            _lampPositions.Add(parent.TransformPoint(position));
            Ellipsoid(parent, "Sconce bracket", position, new Vector3(.23f,.42f,.21f), HotelGold);
            Ellipsoid(parent, "Frosted lamp", position + new Vector3(0,.18f,-.13f),
                new Vector3(.26f,.36f,.24f), Color.Lerp(color, Paper,.45f), true);
        }

        private void EvidenceBoard(Transform parent, Vector3 center)
        {
            var board = Group("Audit pinboard", parent, center);
            Block(board, "Walnut frame", Vector3.zero, new Vector3(2.1f, 1.05f, .12f), OldWood);
            Block(board, "Cork", Vector3.back * .075f, new Vector3(1.99f,.94f,.04f), new Color32(153,104,71,255));
            for (int i = 0; i < 5; i++)
            {
                var point = new Vector3(-.76f + i * .37f, i % 2 == 0 ? .14f : -.15f, -.11f);
                var note = Block(board, "Pinned report", point, new Vector3(.27f,.31f,.014f), Paper);
                note.transform.localRotation = Quaternion.Euler(0,0,i % 2 == 0 ? 7 : -9);
                Block(board, "Snapshot", point + new Vector3(0,.03f,-.013f), new Vector3(.18f,.14f,.012f), Steel);
                if (i < 4)
                    Block(board, "Red thread", point + new Vector3(.185f,i % 2 == 0 ? -.145f : .145f,-.025f),
                        new Vector3(.46f,.018f,.012f), Alarm).transform.localRotation = Quaternion.Euler(0,0,i % 2 == 0 ? -38 : 38);
            }
        }

        private void BakeLampMap()
        {
            // One bilinear sample lights the scenery and moving figures from the same sconces.
            const int size = 128;
            var pixels = new Color32[size * size];
            for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                var point = new Vector2((x + .5f) * .5f - 32, (z + .5f) * .5f - 24);
                float pool = 0;
                foreach (var lamp in _lampPositions)
                {
                    float falloff = Mathf.Max(0, 1 - (point - new Vector2(lamp.x, lamp.z)).sqrMagnitude / 18f);
                    pool = Mathf.Max(pool, falloff * falloff);
                }
                pixels[z * size + x] = new Color32((byte)(255 * pool), 0, 0, 255);
            }
            _lampMap = new Texture2D(size,size,TextureFormat.RGBA32,false,true)
                {filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp};
            _lampMap.SetPixels32(pixels);
            _lampMap.Apply(false,true);
            Shader.SetGlobalTexture("_ShiftLampMap", _lampMap);
        }

        private StationMarker BuildStation(StationDefinition station)
        {
            var zone = HotelLayout.IsLair(station.X, station.Z) ? _lair : _hotel;
            var root = Group(station.Name, zone, new Vector3(station.X, 0.047f, station.Z));
            var accent = StationColor(station.Kind);
            var marker = new StationMarker { Root = root, Kind = station.Kind, Color = accent };
            var plate = Block(root, "Station plate", new Vector3(0f, 0.012f, 0f),
                new Vector3(1.16f, 0.024f, 1.04f), Color.Lerp(Charcoal, accent, 0.22f));
            plate.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            switch (station.Kind)
            {
                case StationKind.GuestRequest:
                    Block(root, "Reception counter", new Vector3(0f, 0.35f, 0.07f),
                        new Vector3(1.13f, 0.70f, 0.62f), OldWood);
                    Block(root, "Reception countertop", new Vector3(0f, 0.72f, 0.07f),
                        new Vector3(1.26f, 0.10f, 0.73f), HotelGold);
                    break;
                case StationKind.Delivery:
                    Block(root, "Service trolley", new Vector3(0f, 0.29f, 0f),
                        new Vector3(0.92f, 0.28f, 0.58f), OldWood);
                    Block(root, "Package", new Vector3(-0.12f, 0.49f, 0f),
                        new Vector3(0.44f, 0.24f, 0.38f), HotelGold);
                    break;
                case StationKind.Entrance:
                case StationKind.Exit:
                    for (var step = 0; step < 4; step++)
                    {
                        Block(root, "Stair tread", new Vector3(0f, 0.075f + 0.09f * step, -0.42f + 0.27f * step),
                            new Vector3(0.80f, 0.14f, 0.24f), Charcoal);
                    }
                    break;
                case StationKind.Ritual:
                    Block(root, "Ritual plinth", new Vector3(0f, 0.26f, 0f),
                        new Vector3(0.83f, 0.53f, 0.83f), Charcoal);
                    Block(root, "Carved stone", new Vector3(0f, 0.56f, 0f),
                        new Vector3(1.05f, 0.11f, 1.05f), Color.Lerp(Charcoal, Violet, 0.4f));
                    break;
                case StationKind.AccessItem:
                    Block(root, "Key locker", new Vector3(0f, 0.26f, 0f),
                        new Vector3(0.55f, 0.53f, 0.50f), OldWood);
                    var key = Group("Service override key", root, new Vector3(0,.58f,-.02f));
                    Ring(key, "Key bow", Vector3.left * .14f, .11f, .045f, HotelGold, 10);
                    Block(key,"Key shaft", Vector3.right * .1f, new Vector3(.32f,.047f,.048f), HotelGold);
                    Block(key,"Key tooth", new Vector3(.21f,0,-.05f), new Vector3(.05f,.047f,.12f), HotelGold);
                    break;
                case StationKind.Rescue:
                    Ring(root,"Captive chamber base",Vector3.up * .08f,.64f,.12f,Electric,20);
                    Ring(root,"Chamber light",Vector3.up * 1.98f,.64f,.055f,Electric,20);
                    for (int i = -1; i <= 1; i++)
                        Block(root,"Chamber rib",new Vector3(i * .48f,1f,.55f - Mathf.Abs(i) * .18f),
                            new Vector3(.045f,1.94f,.045f),Steel);
                    break;
                default:
                    Block(root, "Station housing", new Vector3(0f, 0.32f, 0.03f),
                        new Vector3(0.61f, 0.64f, 0.52f), Steel);
                    break;
            }
            marker.Indicator = Block(root, "Station status", new Vector3(0f, 0.78f, -0.06f),
                new Vector3(0.16f, 0.12f, 0.16f), accent, true);
            marker.Label = Label(root, station.Name, new Vector3(0f, 1.07f, 0f), Paper, 0.16f);
            root.gameObject.SetActive(false);
            return marker;
        }

        private static Color StationColor(StationKind kind)
        {
            switch (kind)
            {
                case StationKind.Emergency:
                    return Alarm;
                case StationKind.Ritual:
                case StationKind.Rescue:
                case StationKind.Entrance:
                case StationKind.Exit:
                    return Violet;
                case StationKind.Repair:
                case StationKind.Security:
                    return Electric;
                default:
                    return HotelGold;
            }
        }

        private Avatar BuildAvatar(int id)
        {
            var root = Group("Employee " + id, _actors);
            var body = Group("Figure", root);
            var shadow = Ellipsoid(root, "Footprint", new Vector3(0f, 0.012f, 0f),
                new Vector3(0.72f, 0.014f, 0.61f), Charcoal);
            shadow.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
            var marker = Group("Local player marker", root);
            Ring(marker, "Local ring", new Vector3(0f, 0.03f, 0f), 0.48f, 0.049f, Electric, 12);
            MergeBlocks(marker);
            return new Avatar
            {
                Root = root, Body = body,
                Label = Label(root, string.Empty, new Vector3(0f, 2.03f, 0f), Paper, 0.16f),
                SelectionRing = marker.gameObject
            };
        }

        private ClueMarker BuildClue(int id, float x, float z)
        {
            var root = Group("Belonging " + id, _world, new Vector3(x, 0.06f, z));
            var outline = Group("Clue outline", root);
            Ring(outline, "Clue outline", Vector3.zero, 0.29f, 0.038f, HotelGold, 8);
            MergeBlocks(outline);
            var pulse = Group("Residual magic", root, Vector3.up * 0.018f);
            Ring(pulse, "Residual magic", Vector3.zero, 0.41f, 0.024f, Violet, 8);
            MergeBlocks(pulse);
            var backing = Block(root, "Brass edging", new Vector3(0f, 0.054f, 0f),
                new Vector3(0.32f, 0.06f, 0.40f), HotelGold);
            backing.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
            var item = Block(root, "Personal item", new Vector3(0f, 0.065f, 0f),
                new Vector3(0.28f, 0.10f, 0.36f), Wine);
            item.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
            return new ClueMarker
            {
                Root = root,
                Pulse = pulse,
                Born = Time.unscaledTime,
                Label = Label(root, "Dropped belonging", new Vector3(0f, 0.51f, 0f), Paper, 0.14f),
                Glint = Block(root, "Item clasp", new Vector3(0f, 0.128f, 0f),
                    new Vector3(0.13f, 0.038f, 0.10f), HotelGold, true)
            };
        }

        private void Ring(Transform parent, string name, Vector3 center, float radius, float width, Color color, int segments)
        {
            var length = 2f * Mathf.Tan(Mathf.PI / segments) * radius + 0.012f;
            for (var i = 0; i < segments; i++)
            {
                var angle = (i + 0.5f) * Mathf.PI * 2f / segments;
                var position = center + new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * radius;
                var block = Block(parent, name, position, new Vector3(length, 0.018f, width), color, true);
                block.transform.localRotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);
            }
        }

        private static Transform Group(string name, Transform parent, Vector3 localPosition = default)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.localPosition = localPosition;
            return group;
        }

        private MeshRenderer Ellipsoid(Transform parent, string name, Vector3 position, Vector3 scale, Color color, bool glow = false)
        {
            var part = Group(name, parent, position);
            part.localScale = scale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = _oval;
            return AddRenderer(part, MaterialFor(color, glow));
        }

        private MeshRenderer Block(Transform parent, string name, Vector3 localPosition, Vector3 scale, Color color,
            bool glow = false)
        {
            var block = Group(name, parent, localPosition);
            block.localScale = scale;
            block.gameObject.AddComponent<MeshFilter>().sharedMesh = _box;
            return AddRenderer(block, MaterialFor(color, glow));
        }

        private static MeshRenderer AddRenderer(Transform parent, Material material)
        {
            var renderer = parent.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private void MergeBlocks(Transform root)
        {
            var batches = new Dictionary<Material, List<CombineInstance>>();
            foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
            {
                var material = filter.GetComponent<MeshRenderer>().sharedMaterial;
                if (!batches.TryGetValue(material, out var batch))
                {
                    batch = new List<CombineInstance>();
                    batches.Add(material, batch);
                }
                batch.Add(new CombineInstance
                {
                    mesh = filter.sharedMesh,
                    transform = root.worldToLocalMatrix * filter.transform.localToWorldMatrix
                });
                filter.gameObject.SetActive(false);
                Destroy(filter.gameObject);
            }

            foreach (var pair in batches)
            {
                var mesh = new Mesh { name = "Merged " + root.name };
                mesh.CombineMeshes(pair.Value.ToArray());
                _mergedMeshes.Add(mesh);
                var block = Group("Merged blocks", root);
                block.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                AddRenderer(block, pair.Key);
            }
        }

        private TextMesh Label(Transform parent, string content, Vector3 position, Color color, float size,
            bool billboard = true)
        {
            var node = Group(content, parent, position);
            var text = node.gameObject.AddComponent<TextMesh>();
            text.font = _font;
            text.GetComponent<MeshRenderer>().sharedMaterial = _font.material;
            text.fontSize = 36;
            text.characterSize = size / 3.6f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.richText = false;
            text.text = content;
            text.color = color;
            if (billboard)
                _labels.Add(text);
            return text;
        }

        private Material MaterialFor(Color color, bool glow = false)
        {
            Color32 compact = color;
            var key = (uint)compact.r | (uint)compact.g << 8 | (uint)compact.b << 16 | (glow ? 1u << 24 : 0);
            if (_materials.TryGetValue(key, out var found))
                return found;

            var material = new Material(_shader) { color = color };
            if (material.HasProperty("_Glow"))
                material.SetFloat("_Glow", glow ? 1f : 0f);
            _materials.Add(key, material);
            return material;
        }

        private static Mesh MakeOval()
        {
            const int sides = 16, bands = 10;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var indices = new List<int>();
            for (int j = 0; j <= bands; j++)
            {
                float phi = Mathf.PI * j / bands;
                for (int i = 0; i < sides; i++)
                {
                    float angle = i * 2 * Mathf.PI / sides;
                    var normal = new Vector3(Mathf.Sin(phi) * Mathf.Cos(angle), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(angle));
                    normals.Add(normal);
                    vertices.Add(normal * 0.5f);
                    if (j == bands) continue;
                    int a = j * sides + i, b = j * sides + (i + 1) % sides;
                    indices.Add(a); indices.Add(b); indices.Add(a + sides);
                    indices.Add(b); indices.Add(b + sides); indices.Add(a + sides);
                }
            }
            var mesh = new Mesh { name = "Staff figure form" };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(indices, 0);
            return mesh;
        }

        private static Mesh MakeBox()
        {
            var points = new List<Vector3>(24);
            var normals = new List<Vector3>(24);
            var triangles = new List<int>(36);
            AddFace(Vector3.forward, Vector3.right, Vector3.up);
            AddFace(Vector3.back, Vector3.left, Vector3.up);
            AddFace(Vector3.right, Vector3.back, Vector3.up);
            AddFace(Vector3.left, Vector3.forward, Vector3.up);
            AddFace(Vector3.up, Vector3.right, Vector3.back);
            AddFace(Vector3.down, Vector3.right, Vector3.forward);
            var box = new Mesh { name = "Hotel block" };
            box.SetVertices(points);
            box.SetNormals(normals);
            box.SetTriangles(triangles, 0);
            return box;

            void AddFace(Vector3 normal, Vector3 u, Vector3 v)
            {
                var first = points.Count;
                points.Add((normal - u - v) * 0.5f);
                points.Add((normal + u - v) * 0.5f);
                points.Add((normal + u + v) * 0.5f);
                points.Add((normal - u + v) * 0.5f);
                for (var index = 0; index < 4; index++)
                    normals.Add(normal);
                triangles.Add(first);
                triangles.Add(first + 1);
                triangles.Add(first + 2);
                triangles.Add(first);
                triangles.Add(first + 2);
                triangles.Add(first + 3);
            }
        }

        private void OnDestroy()
        {
            Shader.SetGlobalVector("_ShiftSight", Vector4.zero);
            if (_sightMap != null) Destroy(_sightMap);
            if (_lampMap != null) Destroy(_lampMap);
            if (_portrait != null) { _portrait.Release(); Destroy(_portrait); }
            if (_castMaterial != null) Destroy(_castMaterial);
            if (_paintedCastMaterial != null) Destroy(_paintedCastMaterial);
            if (_oval != null) Destroy(_oval);
            foreach (var material in _materials.Values)
                Destroy(material);
            foreach (var mesh in _mergedMeshes)
                Destroy(mesh);
            if (_box != null)
                Destroy(_box);
        }
    }
}
