using System.Collections.Generic;
using Hadaf.Presentation;
using Hadaf.Sim.Street;
using UnityEngine;
using UnityEngine.Rendering;

namespace Hadaf.Street
{
    /// The roof the match is played on, built in code: painted court, whitewashed walls with blue trim, wire fence,
    /// goals, neighbours on the roofs around, laundry, water tanks and strings of bulbs under an evening sky.
    public sealed class Rooftop
    {
        public Light Sun; public Material Bulbs; public HaibaCrowd Crowd;
        readonly Transform _root; readonly Shader _lit, _unlit; readonly StreetTuning _t; System.Random _r = new System.Random(21); Transform _put;
        readonly Material _people, _card; Material _court; HaibaMany _many; readonly List<HaibaMany.Item> _windows = new List<HaibaMany.Item>();
        readonly Material _cut, _ground, _water; public readonly List<Light> Floods = new List<Light>();

        static readonly Color White = new Color(0.90f, 0.87f, 0.81f), Blue = new Color(0.10f, 0.33f, 0.62f), Roof = new Color(0.62f, 0.53f, 0.44f);

        public Rooftop(Transform parent, StreetTuning t, Material lit, Material unlit, Material cutout, Material ground, Material water, Material many, Material people, Material masonry, Material card, Material net)
        {
            _t = t; _lit = lit.shader; _unlit = unlit.shader; _cut = cutout; _ground = ground; _water = water;
            _root = new GameObject("Rooftop").transform; _root.SetParent(parent, false); _put = _root;
            float t0 = Time.realtimeSinceStartup, t1, t2, t3; _people = people; _card = card; _netLook = net; _many = _root.gameObject.AddComponent<HaibaMany>(); _many.Look = many; Lights(); Court(); Walls(); Basin(); Strings(); Goals(); People();
            // Everything that stands still: what can never be seen goes, the light of the sky is worked out, and few meshes are left (StreetMasonry).
            _paint = new Vector3(0.05f, 0.18f, 0.20f); float sx = _t.Length + 6f, sz = _t.Width + 6f; _slab = new StreetMasonry.Block { Lo = new Vector3(-sx / 2f, -0.06f, -sz / 2f), Hi = new Vector3(sx / 2f, 0f, sz / 2f), Colour = _paint }; _masonry = masonry;
            t1 = Time.realtimeSinceStartup; _near = StreetMasonry.Build(_root, _lit, _masonry, _root, new[] { _slab }, HL, HW, Culls); _nearReport = StreetMasonry.Report; t2 = Time.realtimeSinceStartup; _court.SetTexture("_Baked", StreetMasonry.Floor(sx, sz, _near));
            t3 = Time.realtimeSinceStartup;                       // the houses round it come with the match (Quarter)
            var still = new List<GameObject>(); foreach (var r in _root.GetComponentsInChildren<MeshRenderer>()) if (r.name == "Cord" || r.name == "Wire") still.Add(r.gameObject); StaticBatchingUtility.Combine(still.ToArray(), _root.gameObject);
            Garden(); Leds(); Debug.Log($"HADAF_ROOF built {t1 - t0:0.00} masonry {t2 - t1:0.00} floor {t3 - t2:0.00} garden {Time.realtimeSinceStartup - t3:0.00}"); Debug.Log($"HADAF_MANY {_many.Count} in {_many.Parts} parts");
        }

        // ------------------------------------------------------------------ whose neighbourhood it is
        static bool Culls => !Hadaf.Platform.CommandLine.Current.Has("seeall"); Vector3 _paint; StreetMasonry.Block _slab; StreetMasonry.Block[] _near; Material _masonry; Transform _city; int _quarter = -2; string _nearReport;
        /// What a neighbourhood is built of: its four plasters and how far they have worn, its doors, how high it climbs away from the court, how close its houses stand,
        /// and how often there is a tank, a hut on the roof, a dome, or washing.
        struct Manner { public Color A, B, C, D, Door, Roof; public float Worn, Climb, Tank, Hut, Dome, Wash; public int Houses; }
        static readonly Manner[] Manners =
        {
            new Manner { A = White, B = new Color(0.84f, 0.74f, 0.60f), C = new Color(0.78f, 0.62f, 0.50f), D = new Color(0.86f, 0.80f, 0.74f), Door = Blue, Roof = Roof, Worn = 1f, Climb = 1f, Tank = 0.35f, Hut = 0.20f, Dome = 0.13f, Wash = 0.17f, Houses = 150 },
            // by the harbour: white and blue, low, domes and washing
            new Manner { A = new Color(0.93f, 0.93f, 0.90f), B = new Color(0.88f, 0.90f, 0.90f), C = new Color(0.70f, 0.82f, 0.88f), D = new Color(0.92f, 0.89f, 0.82f), Door = new Color(0.08f, 0.40f, 0.72f), Roof = new Color(0.74f, 0.72f, 0.68f), Worn = 0.6f, Climb = 0.35f, Tank = 0.12f, Hut = 0.14f, Dome = 0.34f, Wash = 0.32f, Houses = 150 },
            // round the market: rose, cream and green doors, close together
            new Manner { A = new Color(0.90f, 0.80f, 0.68f), B = new Color(0.86f, 0.66f, 0.58f), C = new Color(0.92f, 0.86f, 0.74f), D = new Color(0.78f, 0.52f, 0.44f), Door = new Color(0.10f, 0.42f, 0.34f), Roof = new Color(0.66f, 0.50f, 0.42f), Worn = 1.2f, Climb = 0.6f, Tank = 0.18f, Hut = 0.24f, Dome = 0.28f, Wash = 0.24f, Houses = 175 },
            // on the hill: stone and ochre, climbing steeply
            new Manner { A = new Color(0.80f, 0.68f, 0.52f), B = new Color(0.70f, 0.56f, 0.42f), C = new Color(0.62f, 0.50f, 0.42f), D = new Color(0.86f, 0.76f, 0.62f), Door = new Color(0.16f, 0.40f, 0.26f), Roof = new Color(0.60f, 0.44f, 0.34f), Worn = 1.5f, Climb = 2.1f, Tank = 0.26f, Hut = 0.34f, Dome = 0.08f, Wash = 0.14f, Houses = 165 },
            // under the citadel: cut stone, high and close, a few domes
            new Manner { A = new Color(0.68f, 0.64f, 0.57f), B = new Color(0.58f, 0.54f, 0.48f), C = new Color(0.74f, 0.70f, 0.62f), D = new Color(0.52f, 0.49f, 0.46f), Door = new Color(0.38f, 0.16f, 0.10f), Roof = new Color(0.48f, 0.44f, 0.39f), Worn = 1.9f, Climb = 1.7f, Tank = 0.10f, Hut = 0.44f, Dome = 0.20f, Wash = 0.08f, Houses = 170 },
            // the new blocks: pale, tall and clean, full of lit windows
            new Manner { A = new Color(0.86f, 0.87f, 0.88f), B = new Color(0.76f, 0.79f, 0.82f), C = new Color(0.88f, 0.84f, 0.78f), D = new Color(0.66f, 0.70f, 0.75f), Door = new Color(0.20f, 0.22f, 0.30f), Roof = new Color(0.55f, 0.55f, 0.56f), Worn = 0.3f, Climb = 2.8f, Tank = 0.42f, Hut = 0.30f, Dome = 0f, Wash = 0.10f, Houses = 120 },
        };

        /// How a neighbourhood paints its court: the field and what is laid into it, the two areas, the lines, the figure (Paint), the caps of the walls and their plaster, the goals and their nets.
        struct Ground { public Color Field, Inlay, Area, Line, Mark, Cap, Plaster, Frame, Net, Net2; public int Figure, Band; public float Cell; }
        static Color C(float r, float g, float b) => new Color(r, g, b, 1f);
        static readonly Ground[] Grounds =
        {
            new Ground { Field = C(0.09f, 0.36f, 0.40f), Inlay = C(0.09f, 0.36f, 0.40f), Area = C(0.80f, 0.42f, 0.22f), Line = C(0.94f, 0.90f, 0.80f), Mark = C(0.80f, 0.42f, 0.22f), Cap = Blue, Plaster = C(1f, 1f, 1f), Frame = C(0.95f, 0.95f, 0.93f), Net = C(0.96f, 0.96f, 0.94f), Net2 = Color.white, Cell = 0.16f },
            // the Sea: waves, sand, a compass, fishing nets
            new Ground { Field = C(0.07f, 0.27f, 0.52f), Inlay = C(0.13f, 0.40f, 0.66f), Area = C(0.80f, 0.68f, 0.46f), Line = C(0.95f, 0.95f, 0.92f), Mark = C(0.95f, 0.95f, 0.92f), Cap = C(0.86f, 0.90f, 0.92f), Plaster = C(0.92f, 1.00f, 1.08f), Frame = C(0.90f, 0.45f, 0.12f), Net = C(0.16f, 0.62f, 0.60f), Net2 = C(0.93f, 0.55f, 0.16f), Band = 7, Cell = 0.15f, Figure = 1 },
            // the Market: a carpet
            new Ground { Field = C(0.08f, 0.34f, 0.26f), Inlay = C(0.12f, 0.43f, 0.33f), Area = C(0.60f, 0.16f, 0.24f), Line = C(0.95f, 0.84f, 0.60f), Mark = C(0.86f, 0.55f, 0.16f), Cap = C(0.72f, 0.14f, 0.36f), Plaster = C(1.06f, 0.90f, 0.82f), Frame = C(0.93f, 0.72f, 0.20f), Net = C(0.96f, 0.94f, 0.90f), Net2 = C(0.88f, 0.22f, 0.50f), Band = 2, Cell = 0.16f, Figure = 2 },
            // the Mountain: beaten earth, chevrons, rope
            new Ground { Field = C(0.52f, 0.29f, 0.17f), Inlay = C(0.60f, 0.36f, 0.22f), Area = C(0.20f, 0.34f, 0.20f), Line = C(0.93f, 0.88f, 0.76f), Mark = C(0.20f, 0.34f, 0.20f), Cap = C(0.20f, 0.42f, 0.24f), Plaster = C(0.92f, 0.78f, 0.60f), Frame = C(0.44f, 0.27f, 0.15f), Net = C(0.74f, 0.60f, 0.40f), Net2 = Color.white, Cell = 0.21f, Figure = 3 },
            // the Citadel: flagstones, battlements, iron
            new Ground { Field = C(0.36f, 0.36f, 0.38f), Inlay = C(0.42f, 0.42f, 0.43f), Area = C(0.44f, 0.12f, 0.11f), Line = C(0.88f, 0.87f, 0.84f), Mark = C(0.44f, 0.12f, 0.11f), Cap = C(0.42f, 0.12f, 0.10f), Plaster = C(0.72f, 0.70f, 0.68f), Frame = C(0.25f, 0.26f, 0.29f), Net = C(0.58f, 0.61f, 0.66f), Net2 = Color.white, Cell = 0.18f, Figure = 4 },
            // the Light: night blue and gold rays
            new Ground { Field = C(0.09f, 0.10f, 0.24f), Inlay = C(0.15f, 0.15f, 0.33f), Area = C(0.30f, 0.16f, 0.46f), Line = C(0.96f, 0.80f, 0.42f), Mark = C(0.96f, 0.72f, 0.26f), Cap = C(0.94f, 0.72f, 0.24f), Plaster = C(0.86f, 0.88f, 1.02f), Frame = C(0.96f, 0.76f, 0.28f), Net = C(0.98f, 0.86f, 0.50f), Net2 = C(0.62f, 0.55f, 0.95f), Band = 4, Cell = 0.16f, Figure = 5 },
        };

        /// A neighbourhood once built is kept, out of sight, until it is wanted again: six of them at the most, some 5 MB each.
        sealed class Town { public GameObject City; public Texture2D Court; public List<HaibaMany.Item> Windows; public string Report; }
        readonly Dictionary<int, Town> _towns = new Dictionary<int, Town>();
        /// The houses round the court for a chapter of the story (-1: our own), grown from its number: always the same ones for the same chapter.
        public void Quarter(int chapter)
        {
            if (chapter == _quarter) return; _quarter = chapter; float began = Time.realtimeSinceStartup; var own = Grounds[Mathf.Clamp(chapter + 1, 0, Grounds.Length - 1)]; bool kept = _towns.TryGetValue(chapter, out var town); if (!kept) _towns[chapter] = town = new Town { Court = Paint(own) }; float painted = Time.realtimeSinceStartup; _court.SetTexture("_BaseMap", town.Court); Nets(own.Cell, own.Net, own.Net2, own.Band);
            Shader.SetGlobalVector("_HaibaCap", own.Cap); Shader.SetGlobalVector("_HaibaOwnWall", own.Plaster); Shader.SetGlobalVector("_HaibaFrame", own.Frame);
            if (_city) { _city.gameObject.SetActive(false); _many.Clear(HaibaMany.Kind.Window); }
            if (kept) { _city = town.City.transform; town.City.SetActive(true); StreetMasonry.Report = town.Report; _many.Add(HaibaMany.Kind.Window, town.Windows, false, 34f); Debug.Log($"HADAF_QUARTER {chapter} kept ms {(Time.realtimeSinceStartup - began) * 1000f:0}"); return; }
            _windows.Clear(); _city = new GameObject("City").transform; _city.SetParent(_root, false); var home = _put; _put = _city; _r = new System.Random(21 + 37 * (chapter + 1)); City(Manners[Mathf.Clamp(chapter + 1, 0, Manners.Length - 1)]); _put = home; float housed = Time.realtimeSinceStartup;
            var walls = StreetMasonry.Build(_city, _lit, _masonry, _city, _near, HL, HW, Culls); StreetMasonry.Report = _nearReport + "\n" + StreetMasonry.Report; int windows = _windows.Count;
            if (Culls) { var eyes = StreetMasonry.Eyes(HL, HW); _windows.RemoveAll(w => !StreetMasonry.Seen(new[] { (Vector3)w.At + new Vector3(-0.4f, 0.55f, -0.1f), (Vector3)w.At + new Vector3(0.4f, 0.55f, -0.1f), (Vector3)w.At + new Vector3(0f, -0.55f, -0.1f) }, eyes, walls, -1)); }
            town.City = _city.gameObject; town.Windows = new List<HaibaMany.Item>(_windows); town.Report = StreetMasonry.Report; _many.Add(HaibaMany.Kind.Window, _windows, false, 34f); Debug.Log($"HADAF_QUARTER {chapter} windows {windows}->{_windows.Count} ms {(Time.realtimeSinceStartup - began) * 1000f:0} (court {(painted - began) * 1000f:0} houses {(housed - painted) * 1000f:0})");
        }

        float HL => _t.Length * 0.5f; float HW => _t.Width * 0.5f;
        float R(float a, float b) => a + (b - a) * (float)_r.NextDouble();

        Material Lit(Color c, float smooth = 0.1f) { var m = new Material(_lit); m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Detail", smooth < 0.35f ? 1f : 0.2f); return m; }
        /// Plaster fallen off here and there, and the bricks behind it.
        Material Bricked(Color c, float worn, float keep = 0f) { var m = Lit(c); m.SetFloat("_Set", 1f); m.SetFloat("_Worn", worn); m.SetFloat("_Keep", keep); return m; }
        /// The blue cap of a wall, from the trim sheet.
        Material Capped() { var m = Lit(Blue, 0.3f); m.SetFloat("_Trim", 1f); return m; }
        Material Steel(Color c) { var m = Lit(c, 0.4f); m.SetFloat("_Set", 3f); return m; }
        Material Flat(Color c) { var m = new Material(_unlit); m.SetColor("_BaseColor", c); return m; }

        GameObject Shape(PrimitiveType type, Vector3 at, Vector3 size, Material m, bool shadow = true, Quaternion? rot = null)
        {
            var g = GameObject.CreatePrimitive(type); Object.Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(_put, false); g.transform.localPosition = at; g.transform.localScale = size; if (rot.HasValue) g.transform.localRotation = rot.Value;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return g;
        }
        GameObject Box(float x, float y, float z, float sx, float sy, float sz, Material m, bool shadow = true) => Shape(PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(sx, sy, sz), m, shadow);

        void Lights()
        {
            Sun = new GameObject("Sun").AddComponent<Light>(); Sun.transform.SetParent(_root, false);
            Sun.type = LightType.Directional; Sun.shadows = LightShadows.Soft; Sun.intensity = 1.55f; Sun.color = new Color(1f, 0.80f, 0.58f); Sun.transform.rotation = Quaternion.Euler(34f, 52f, 0f);
            RenderSettings.sun = Sun; RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.66f, 0.64f, 0.78f); RenderSettings.ambientEquatorColor = new Color(0.66f, 0.55f, 0.52f); RenderSettings.ambientGroundColor = new Color(0.26f, 0.22f, 0.22f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear; RenderSettings.fogColor = new Color(0.86f, 0.60f, 0.48f); RenderSettings.fogStartDistance = 45f; RenderSettings.fogEndDistance = 190f;
        }

        /// 0 sunset, 1 night under the floodlights, 2 midday.
        public void Light(int kind)
        {
            if (kind == _kind) return; _kind = kind; if (_sky) _sky.SetActive(false); var sun = kind == 1 ? new Vector3(0.3f, 0.5f, 0.6f) : new Vector3(-0.8f, 0.25f, 0.5f); if (_skies[kind]) { _sky = _skies[kind]; _sky.SetActive(true); } else _sky = _skies[kind] = Sky.Build(_root, kind == 1 ? "night" : kind == 2 ? "day" : "evening", sun, _unlit);
            void Set(Color c, float power, float down, float round, Color top, Color middle, Color ground, Color fog, float from, float to)
            {
                Sun.color = c; Sun.intensity = power; Sun.transform.rotation = Quaternion.Euler(down, round, 0f); RenderSettings.ambientSkyColor = top; RenderSettings.ambientEquatorColor = middle; RenderSettings.ambientGroundColor = ground; RenderSettings.fogColor = fog; RenderSettings.fogStartDistance = from; RenderSettings.fogEndDistance = to;
            }
            if (kind == 1) Set(new Color(0.95f, 0.96f, 1f), 1.0f, 58f, 24f, new Color(0.26f, 0.28f, 0.40f), new Color(0.29f, 0.27f, 0.33f), new Color(0.11f, 0.10f, 0.12f), new Color(0.07f, 0.08f, 0.15f), 30f, 130f);
            else if (kind == 2) Set(new Color(1f, 0.95f, 0.86f), 1.30f, 54f, 38f, new Color(0.46f, 0.52f, 0.62f), new Color(0.42f, 0.42f, 0.42f), new Color(0.24f, 0.22f, 0.20f), new Color(0.74f, 0.82f, 0.90f), 55f, 230f);
            else Set(new Color(1f, 0.80f, 0.58f), 1.55f, 34f, 52f, new Color(0.66f, 0.64f, 0.78f), new Color(0.66f, 0.55f, 0.52f), new Color(0.26f, 0.22f, 0.22f), new Color(0.86f, 0.60f, 0.48f), 45f, 190f);
            if (_lamps == null) { _lamps = new GameObject("Lamps"); _lamps.transform.SetParent(_root, false); var pole = Lit(new Color(0.22f, 0.23f, 0.26f), 0.4f); var glow = Flat(new Color(5f, 5.3f, 6f)); foreach (float s in new[] { -1f, 1f }) { Lamp(s * (HL - 5f), pole, glow, s); } }
            _lamps.SetActive(kind == 1);
        }
        int _kind = -1; GameObject _sky, _lamps; readonly GameObject[] _skies = new GameObject[3];

        /// A floodlight on a mast behind the crowd, and the pool of light it throws.
        void Lamp(float x, Material pole, Material glow, float s)
        {
            float z = HW + 5f; var parts = new[] { Shape(PrimitiveType.Cylinder, new Vector3(x, 3.5f, z), new Vector3(0.18f, 5.5f, 0.18f), pole, false), Shape(PrimitiveType.Cube, new Vector3(x, 9f, z), new Vector3(2.6f, 1.1f, 0.18f), pole, false) }; foreach (var g in parts) g.transform.SetParent(_lamps.transform, true);
            for (int i = 0; i < 8; i++) Shape(PrimitiveType.Sphere, new Vector3(x - 0.96f + i % 4 * 0.64f, 8.74f + i / 4 * 0.5f, z - 0.1f), new Vector3(0.44f, 0.4f, 0.12f), glow, false).transform.SetParent(_lamps.transform, true);
            var l = new GameObject("Flood").AddComponent<Light>(); l.transform.SetParent(_lamps.transform, false); l.type = LightType.Spot; l.spotAngle = 95f; l.innerSpotAngle = 50f; l.range = 40f; l.intensity = 120f; l.color = new Color(1f, 0.95f, 0.86f); l.shadows = LightShadows.None; Floods.Add(l); l.transform.position = new Vector3(x, 9f, z - 0.4f); l.transform.rotation = Quaternion.LookRotation(new Vector3(-s * 4f, -9f, -HW - 3f));
        }

        // The nets (StreetNet): a goal gives the ball to one of them until it is out again.
        readonly StreetNet[] _nets = new StreetNet[2]; Material _netLook;
        public void Net(Vector3 at, Vector3 speed) => _nets[at.x < 0f ? 0 : 1].Enter(at, speed);
        public bool Caught => _nets[0].Has || _nets[1].Has;
        public void Sway(float dt) { foreach (var n in _nets) n.Move(dt); }
        /// The ball as the nets have it: `at` is where the simulation has it.
        public Vector3 Netted(Vector3 at) { foreach (var n in _nets) if (n.Has) { if (Mathf.Abs(at.x) > HL - 0.6f) return n.Ball; n.Leave(); } return at; }
        void Nets(float cell, Color one, Color two, int band) { for (int i = 0; i < 2; i++) { _nets[i]?.Gone(); _nets[i] = new StreetNet(_root, _netLook, i == 0 ? -1f : 1f, HL, _t.GoalWidth * 0.5f + 0.06f, _t.GoalHeight + 0.06f, _t.GoalDepth, cell, one, two, band); } }

        // ------------------------------------------------------------------ the painted court
        const int CourtW = 2048; int CourtH => Mathf.RoundToInt(CourtW * (_t.Width + 6f) / (_t.Length + 6f)); byte[] _worn, _shade;
        void Court()
        {
            // What time has done to it is the same whoever paints it: where the paint has gone, and how the slab is stained.
            int W = CourtW, H = CourtH; float sx = _t.Length + 6f, sz = _t.Width + 6f, m = sx / W; _worn = new byte[W * H]; _shade = new byte[W * H];
            System.Threading.Tasks.Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    float X = (x + 0.5f) * m - sx * 0.5f, Z = (y + 0.5f) * m - sz * 0.5f, n = Mathf.PerlinNoise(X * 0.35f + 40f, Z * 0.35f + 9f), f = Mathf.PerlinNoise(X * 2.7f + 3f, Z * 2.7f + 71f), g = Mathf.PerlinNoise(X * 13f, Z * 13f);
                    _worn[y * W + x] = (byte)(255f * Mathf.Clamp01((n * 0.6f + f * 0.4f - 0.64f) * 3f)); _shade[y * W + x] = (byte)(255f * Mathf.Clamp01(0.6f * f + 0.4f * g));
                }
            });
            _court = new Material(_ground); Shape(PrimitiveType.Plane, Vector3.zero, new Vector3(sx / 10f, 1f, sz / 10f), _court, false, Quaternion.Euler(0f, 180f, 0f)).layer = StreetLook.NotMirrored;
        }

        Texture2D Paint(Ground o)
        {
            int W = CourtW, H = CourtH; float sx = _t.Length + 6f, sz = _t.Width + 6f, m = sx / W, hl = HL, hw = HW, gw = _t.GoalWidth * 0.5f; var px = new Color32[W * H]; var bare = new Color(0.50f, 0.44f, 0.38f); float Tri(float v) => Mathf.Abs(Mathf.Repeat(v, 1f) - 0.5f) * 2f;
            System.Threading.Tasks.Parallel.For(0, H, y =>
            {
                for (int x = 0; x < W; x++)
                {
                    float X = (x + 0.5f) * m - sx * 0.5f, Z = (y + 0.5f) * m - sz * 0.5f, ax = Mathf.Abs(X), az = Mathf.Abs(Z), r = Mathf.Sqrt(X * X + Z * Z), gx = hl - ax, dz = Mathf.Max(0f, az - gw), area = Mathf.Sqrt(gx * gx + dz * dz); bool inside = ax < hl && az < hw;
                    float s1 = Mathf.Max(ax, az), s2 = (ax + az) * 0.7071f, star = Mathf.Min(s1, s2), on = 0f; int middle = 0;        // on: how much inlay; middle: 1 its colour, 2 the line's
                    if (inside) switch (o.Figure)
                    {
                        case 1: on = Mathf.Clamp01((Mathf.Sin(Z * 2.1f + 0.75f * Mathf.Sin(X * 0.95f)) - 0.35f) * 9f); { float a = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(Z, X) * 1.2732f + 0.5f, 1f) - 0.5f) * 2f, tip = 1.9f - 1.35f * a; middle = r < tip ? 1 : 0; if (r > 2.2f && r < 2.34f) middle = 2; if (r < 0.32f) middle = 1; } break;
                        case 2: { float d = Tri(X / 2.4f) + Tri(Z / 2.4f); on = Mathf.Clamp01((d - 1f) * 14f); if (d < 0.30f) on = 1f; float k = ax * 0.72f + az; middle = k < 0.7f ? 2 : k < 1.15f ? 1 : k < 1.30f ? 2 : k < 1.95f ? 1 : k < 2.08f ? 2 : 0; } break;
                        case 3: on = Mathf.Clamp01((Tri((ax - az * 0.55f) / 3.2f) - 0.5f) * 22f); { float peak = 1.5f - ax * 1.25f, low = 0.9f - Mathf.Abs(ax - 1.15f) * 1.3f; middle = Z > -0.75f && (Z < peak - 0.25f || Z < low - 0.2f) ? (Z > peak - 0.85f && Z < peak - 0.25f && ax < 0.6f ? 2 : 1) : 0; } break;
                        case 4: { float row = Mathf.Floor(Z / 1.25f), u = Mathf.Repeat(X + (row % 2 == 0 ? 0f : 0.95f), 1.9f), v = Mathf.Repeat(Z, 1.25f); on = ((int)Mathf.Floor((X + (row % 2 == 0 ? 0f : 0.95f)) / 1.9f) * 7 + (int)row * 5 & 3) == 0 ? 1f : 0f; if (Mathf.Min(Mathf.Min(u, 1.9f - u), Mathf.Min(v, 1.25f - v)) < 0.03f) on = -0.9f; bool tooth = Mathf.Repeat(ax + 0.25f, 1f) < 0.5f; middle = s1 < 1.5f || s1 < 1.8f && tooth && az >= ax || ax < 1.8f && Mathf.Repeat(az + 0.25f, 1f) < 0.5f && ax > az && ax >= 1.5f ? (s1 < 0.85f && s1 > 0.62f ? 2 : 1) : 0; } break;
                        case 5: { float ray = Tri(Mathf.Atan2(Z, X) * 16f / 6.28318f); on = r > 3f ? Mathf.Clamp01((ray - 0.5f) * r * 5f) : 0f; middle = r < 0.95f ? 1 : r > 1.12f && r < 2.3f && ray > 0.38f + 0.27f * r ? 1 : 0; } break;
                        default: middle = star < 0.55f ? 2 : star < 1.2f ? 1 : star < 1.75f ? 2 : 0; break;
                    }
                    Color c = !inside ? bare : area < 5f ? o.Area : on < 0f ? o.Field * (1f + 0.35f * on) : Color.Lerp(o.Field, o.Inlay, on); if (inside && middle > 0) c = middle == 1 ? o.Mark : o.Line;
                    float l = 9f; if (inside) { l = middle > 0 || r < 1.75f ? 9f : ax; l = Mathf.Min(l, Mathf.Abs(r - 3f)); l = Mathf.Min(l, Mathf.Abs(area - 5f)); l = Mathf.Min(l, Mathf.Min(hl - ax, hw - az) - 0.12f); }
                    // The slab under the paint was poured in 4 m squares; the joints show faintly.
                    float joint = Mathf.Min(Mathf.Abs(Mathf.Repeat(X + 2f, 4f) - 2f), Mathf.Abs(Mathf.Repeat(Z + 2f, 4f) - 2f)); int at = y * W + x;
                    c = Color.Lerp(c, bare, inside ? _worn[at] / 255f * 0.28f : 0f); if (joint < 0.018f) c *= 0.88f; c = Color.Lerp(o.Line, c, Mathf.Clamp01((l - 0.055f) / m + 0.5f)); c *= 0.90f + 0.20f * _shade[at] / 255f; c.a = 1f; px[at] = c;
                }
            });
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, true) { anisoLevel = 8, wrapMode = TextureWrapMode.Clamp, name = "Court" }; tex.SetPixels32(px); tex.Apply(true); float t0 = Time.realtimeSinceStartup; tex.Compress(true); Debug.Log($"HADAF_COURT compress {(Time.realtimeSinceStartup - t0) * 1000f:0}"); tex.Apply(false, true); return tex;
        }

        void Walls()
        {
            var white = Bricked(White, 0.45f); white.SetFloat("_Wash", 0.5f); var far = Bricked(White, 0.55f, 10.3f); far.SetFloat("_Glint", 0.55f); far.SetFloat("_Wash", 0.5f); var blue = Capped(); var tiles = Lit(White); tiles.SetFloat("_Set", 2f); var wire = Lit(new Color(0.30f, 0.32f, 0.35f), 0.4f); wire.SetFloat("_Trim", 3f);
            const float T = 0.35f, H = 1.25f, Near = 0.2f; float top = 4.6f, gw = _t.GoalWidth * 0.5f + 0.1f;
            // Far side and ends: low wall, blue cap, fence. Near side: a low kerb only, so it hides nothing.
            Box(0f, H / 2f, HW + T / 2f, _t.Length + 2f * T, H, T, far); Box(0f, H + 0.05f, HW + T / 2f, _t.Length + 2f * T + 0.1f, 0.1f, T + 0.1f, blue);
            Box(0f, 0.16f, HW - 0.005f, _t.Length, 0.32f, 0.02f, tiles, false);
            Box(0f, Near / 2f, -HW - T / 2f, _t.Length + 2f * T, Near, T, white); Box(0f, Near + 0.03f, -HW - T / 2f, _t.Length + 2f * T + 0.1f, 0.06f, T + 0.1f, blue);
            foreach (float s in new[] { -1f, 1f })
                foreach (float e in new[] { -1f, 1f })
                {
                    float w = HW - gw; float z = e * (gw + w / 2f);
                    Box(s * (HL + T / 2f), H / 2f, z, T, H, w, white); Box(s * (HL + T / 2f), H + 0.05f, z, T + 0.1f, 0.1f, w, blue);
                    Box(s * (HL - 0.005f), 0.16f, z, 0.02f, 0.32f, w, tiles, false);
                }
            var mesh = Fence();
            Panel(new Vector3(0f, (H + top) / 2f, HW + T / 2f), _t.Length, top - H, 0f, mesh);
            foreach (float s in new[] { -1f, 1f }) Panel(new Vector3(s * (HL + T / 2f), (_t.GoalHeight + 0.2f + top) / 2f, 0f), _t.Width, top - _t.GoalHeight - 0.2f, 90f, mesh);
            for (float x = -HL; x <= HL + 0.1f; x += _t.Length / 8f) Box(x, top / 2f, HW + T / 2f, 0.07f, top, 0.07f, wire);
            foreach (float s in new[] { -1f, 1f }) for (int k = 0; k <= 4; k++) { float z = -HW + _t.Width * k / 4f; if (Mathf.Abs(z) > gw || k == 0) Box(s * (HL + T / 2f), top / 2f, z, 0.07f, top, 0.07f, wire); }
            Box(0f, top, HW + T / 2f, _t.Length, 0.06f, 0.06f, wire); foreach (float s in new[] { -1f, 1f }) Box(s * (HL + T / 2f), top, 0f, 0.06f, 0.06f, _t.Width, wire);
        }

        /// The basin the roof is washed from, along the near side: a white rim with a blue lip, and water over old tiles.
        void Basin()
        {
            var white = Lit(White); var blue = Capped(); const float half = 14f, rim = 0.24f; float near = -HW - 2.75f, far = -HW - 0.62f, mid = (near + far) / 2f, wide = far - near;
            foreach (float z in new[] { near - rim / 2f, far + rim / 2f }) { Box(0f, 0.13f, z, 2f * (half + rim), 0.26f, rim, white); Box(0f, 0.28f, z, 2f * (half + rim) + 0.06f, 0.05f, rim + 0.06f, blue); }
            foreach (float s in new[] { -1f, 1f }) { Box(s * (half + rim / 2f), 0.13f, mid, rim, 0.26f, wide, white); Box(s * (half + rim / 2f), 0.28f, mid, rim + 0.06f, 0.05f, wide, blue); }
            var water = new Material(_water); water.SetVector("_Edge", new Vector4(half, near, far)); Shape(PrimitiveType.Plane, new Vector3(0f, 0.17f, mid), new Vector3(2f * half / 10f, 1f, wide / 10f), water, false).layer = StreetLook.NotMirrored;
        }

        Material Fence()
        {
            const int N = 128; var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = (x + y) % N, v = (x - y + N) % N; float d = Mathf.Min(Mathf.Min(u, N - u), Mathf.Min(v, N - v)) * 0.7071f;
                    px[y * N + x] = new Color32(150, 155, 160, (byte)(Mathf.Clamp01(5.5f - d) * 255f));
                }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true) { anisoLevel = 8, name = "Wire" }; tex.SetPixels32(px); tex.Apply(true, true);
            var m = new Material(_cut); m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", new Color(0.55f, 0.57f, 0.6f)); m.SetFloat("_Cutoff", 0.35f); return m;
        }

        void Panel(Vector3 at, float w, float h, float yaw, Material m)
        {
            var own = new Material(m); own.SetTextureScale("_BaseMap", new Vector2(w / 0.34f, h / 0.34f));
            foreach (float turn in new[] { 0f, 180f }) Shape(PrimitiveType.Quad, at, new Vector3(w, h, 1f), own, false, Quaternion.Euler(0f, yaw + turn, 0f)).name = "Wire";
        }

        void Goals()
        {
            var frame = Lit(new Color(0.95f, 0.95f, 0.93f), 0.5f); frame.SetFloat("_Wash", 1f);     // 1: the colour is the neighbourhood's (HaibaMasonry.shader)
            float gw = _t.GoalWidth * 0.5f + 0.06f, gh = _t.GoalHeight + 0.06f;
            foreach (float s in new[] { -1f, 1f })
            {
                float x = s * HL;
                foreach (float z in new[] { -gw, gw }) Shape(PrimitiveType.Cylinder, new Vector3(x, gh / 2f, z), new Vector3(0.12f, gh / 2f, 0.12f), frame);
                Shape(PrimitiveType.Cylinder, new Vector3(x, gh, 0f), new Vector3(0.12f, gw + 0.06f, 0.12f), frame, true, Quaternion.Euler(90f, 0f, 0f));
            }
        }

        // ------------------------------------------------------------------ the neighbourhood
        void City(Manner how)
        {
            var walls = new[] { Bricked(how.A, Mathf.Min(0.9f, 0.12f * how.Worn)), Bricked(how.B, Mathf.Min(0.9f, 0.25f * how.Worn)), Bricked(how.C, Mathf.Min(0.9f, 0.4f * how.Worn)), Bricked(how.D, Mathf.Min(0.9f, 0.2f * how.Worn)) };
            var roof = Lit(how.Roof); var blue = Lit(how.Door, 0.3f); var tank = Steel(new Color(0.86f, 0.87f, 0.88f)); float hut = how.Tank + how.Hut, dome = hut + how.Dome, wash = dome + how.Wash;
            // The building underfoot, then blocks in rings round it; lower ones near, so the court stands out.
            Box(0f, -8.06f, 0f, _t.Length + 6f, 16f, _t.Width + 6f, walls[1], false).layer = StreetLook.NotMirrored;
            var taken = new List<Rect>(); var own = new Rect(-HL - 4.5f, -HW - 14f, _t.Length + 9f, _t.Width + 18.5f);
            for (int n = 0; n < 620 && taken.Count < how.Houses; n++)
            {
                float w = R(6f, 13f), l = R(6f, 12f), x = R(-85f, 85f), z = R(-20f, 120f); var rect = new Rect(x - w / 2f, z - l / 2f, w, l);
                if (rect.Overlaps(own)) continue; bool hit = false; foreach (var o in taken) if (o.Overlaps(rect)) { hit = true; break; }
                if (hit) continue; taken.Add(rect);
                float far = Mathf.Max(0f, new Vector2(Mathf.Max(0f, Mathf.Abs(x) - HL), Mathf.Max(0f, z - HW)).magnitude), top = R(-4.5f, -0.8f) + Mathf.Min(6f, far * 0.07f) * how.Climb * R(0f, 1f), h = 24f;
                var m = walls[_r.Next(walls.Length)]; bool near = far < 45f;
                Box(x, top - h / 2f, z, w, h, l, m, near); Box(x, top + 0.02f, z, w - 0.5f, 0.06f, l - 0.5f, roof, false);
                if (near) { Box(x, top + 0.3f, z - l / 2f + 0.1f, w, 0.6f, 0.2f, m); Box(x, top + 0.3f, z + l / 2f - 0.1f, w, 0.6f, 0.2f, m); Box(x - w / 2f + 0.1f, top + 0.3f, z, 0.2f, 0.6f, l, m); Box(x + w / 2f - 0.1f, top + 0.3f, z, 0.2f, 0.6f, l, m); }
                // Windows on the side seen from the court; some are lit.
                for (float y = top - 1.9f; y > top - 9f; y -= 3f) for (float a = -w / 2f + 1.4f; a < w / 2f - 0.9f; a += 2.4f)
                    { if (_r.NextDouble() < 0.25) continue; bool on = _r.NextDouble() < 0.4; float odd = (float)_r.NextDouble(); _windows.Add(new HaibaMany.Item(new Vector3(x + a, y, z - l / 2f - 0.02f), 1f, Quaternion.identity, Color.Lerp(new Color(1f, 0.62f, 0.28f), new Color(1f, 0.86f, 0.62f), odd), on ? 1.3f : 0f, new Vector3(0.95f, 1.25f, 0.06f), odd)); }
                double k = _r.NextDouble();
                if (k < how.Tank) { Shape(PrimitiveType.Cylinder, new Vector3(x + w * 0.2f, top + 1.1f, z), new Vector3(1.5f, 0.75f, 1.5f), tank); Box(x + w * 0.2f, top + 0.2f, z, 1.3f, 0.4f, 1.3f, walls[2]); }
                else if (k < hut) { Box(x - w * 0.15f, top + 1.2f, z + l * 0.1f, 2.6f, 2.4f, 2.6f, m); Box(x - w * 0.15f, top + 0.95f, z + l * 0.1f - 1.32f, 0.9f, 1.9f, 0.05f, blue, false); }
                else if (k < dome) { Box(x, top + 0.75f, z, w * 0.45f, 1.5f, w * 0.45f, walls[0]); Shape(PrimitiveType.Sphere, new Vector3(x, top + 1.5f, z), Vector3.one * w * 0.42f, walls[0]); }
                else if (k < wash && near) Laundry(x, top, z, w);
                if (k > 0.8) Shape(PrimitiveType.Sphere, new Vector3(x + w * 0.3f, top + 1.3f, z - l * 0.3f), new Vector3(1.1f, 1.1f, 0.22f), tank, true, Quaternion.Euler(-35f, R(-40f, 40f), 0f));
            }
        }

        /// What grows on an old roof: bougainvillea over the far corners, weeds along the walls, and its petals blown about.
        void Garden()
        {
            var leaves = new List<HaibaMany.Item>(); var grass = new List<HaibaMany.Item>(); var petals = new List<HaibaMany.Item>(); var r = new System.Random(77); float F(float a, float b) => a + (b - a) * (float)r.NextDouble(); float G() => (F(-1f, 1f) + F(-1f, 1f) + F(-1f, 1f)) / 2f;
            // A vine: branches that climb the fence and hang over the wall, with leaves round them and the coloured ones outside.
            void Vine(Vector3 root, Vector3 along, Vector3 face, float wide, float high, int branches)
            {
                for (int b = 0; b < branches; b++)
                {
                    float to = F(-0.25f, 1f) * wide, top = F(0.55f, 1f) * high * (1f - 0.45f * Mathf.Abs(to) / wide), hang = F(0.2f, 1.1f), bend = F(-0.4f, 0.4f);
                    for (int k = 0; k < 90; k++)
                    {
                        float u = F(0.12f, 1f), climb = Mathf.Sin(Mathf.Min(u, 0.75f) / 0.75f * 1.571f) * top - Mathf.Max(0f, u - 0.75f) * 4f * hang, thick = 0.10f + 0.16f * Mathf.Sin(u * 3.1416f); float o = G(); var p = root + along * (to * u * u + bend * Mathf.Sin(u * 5f) * 0.3f + G() * thick) + Vector3.up * (climb + G() * thick) + face * (0.06f + 0.10f * Mathf.Sin(u * 3.1416f) + o * 0.09f);
                        bool flower = F(0f, 1f) < 0.25f + 0.55f * u && o > -0.25f; var c = flower ? Color.Lerp(new Color(0.92f, 0.14f, 0.50f), new Color(1f, 0.48f, 0.76f), F(0f, 1f)) : Color.Lerp(new Color(0.24f, 0.46f, 0.16f), new Color(0.50f, 0.66f, 0.26f), F(0f, 1f));
                        var look = Quaternion.LookRotation((face + new Vector3(F(-0.8f, 0.8f), F(-0.2f, 1f), F(-0.8f, 0.8f))).normalized, Vector3.down + new Vector3(F(-0.7f, 0.7f), 0f, F(-0.7f, 0.7f))); leaves.Add(new HaibaMany.Item(p, flower ? F(0.09f, 0.13f) : F(0.10f, 0.17f), look, c, Mathf.Clamp01(0.78f + o * 0.4f), Vector3.one, F(0f, 1f)));
                    }
                }
            }
            foreach (float s in new[] { -1f, 1f })
            {
                Vine(new Vector3(s * (HL - 0.1f), 0.95f, HW + 0.02f), Vector3.left * s, Vector3.back, 5.2f, 3.3f, 26); Vine(new Vector3(s * (HL + 0.02f), 0.95f, HW - 0.1f), Vector3.back, Vector3.left * s, 4.6f, 3.0f, 20);
                for (int k = 0; k < 230; k++) { float d = Mathf.Abs(G()) * 3.2f, e = Mathf.Abs(G()) * 1.6f; Petal(k % 2 == 0 ? new Vector3(s * (HL - 0.1f - d), 0f, HW - 0.06f - e) : new Vector3(s * (HL - 0.06f - e), 0f, HW - 0.1f - d)); }
            }
            void Petal(Vector3 p, float y = 0.014f) { p.y = y; petals.Add(new HaibaMany.Item(p, F(0.055f, 0.085f), Quaternion.Euler(-90f + F(-16f, 16f), F(0f, 360f), 0f), Color.Lerp(new Color(0.90f, 0.12f, 0.46f), new Color(1f, 0.46f, 0.72f), F(0f, 1f)), 0f, new Vector3(1f, 1f, 0.5f), F(0f, 1f))); }
            for (int k = 0; k < 150; k++) Petal(new Vector3(F(-HL + 0.1f, HL - 0.1f), 0f, HW - 0.05f - Mathf.Abs(G()) * 0.5f)); for (int k = 0; k < 90; k++) Petal(new Vector3(F(-HL, HL), 0f, F(-HW, HW))); for (int k = 0; k < 70; k++) Petal(new Vector3(F(-13.5f, 13.5f), 0f, F(-HW - 2.7f, -HW - 0.7f)), 0.185f);
            // Weeds stand in families where dust and water gather.
            void Weeds(Vector3 a, Vector3 b, int families, float deep) { var side = Vector3.Cross(Vector3.up, (b - a).normalized); for (int f = 0; f < families; f++) { var at = Vector3.Lerp(a, b, F(0f, 1f)); int n = r.Next(3, 12); float big = F(0.6f, 1.2f); for (int k = 0; k < n; k++) { var p = at + (b - a).normalized * (G() * 0.35f) + side * (F(0f, 1f) * deep); grass.Add(new HaibaMany.Item(p, big * F(0.10f, 0.23f), Quaternion.Euler(0f, F(0f, 360f), 0f), Color.Lerp(new Color(0.38f, 0.62f, 0.18f), new Color(0.74f, 0.76f, 0.36f), F(0f, 1f)), 0f, new Vector3(1f, F(0.8f, 1.3f), 1f), F(0f, 1f))); } } }
            Weeds(new Vector3(-HL, 0f, HW - 0.02f), new Vector3(HL, 0f, HW - 0.02f), 46, 0.10f); foreach (float s in new[] { -1f, 1f }) foreach (float e in new[] { -1f, 1f }) Weeds(new Vector3(s * (HL - 0.03f), 0f, e * 2.2f), new Vector3(s * (HL - 0.03f), 0f, e * HW), 9, -s * e * 0.10f); Weeds(new Vector3(-HL, 0f, -HW - 0.37f), new Vector3(HL, 0f, -HW - 0.37f), 50, 0.10f);
            _many.Add(HaibaMany.Kind.Leaf, leaves, true, 7f); _many.Add(HaibaMany.Kind.Grass, grass, false, 7f); _many.Add(HaibaMany.Kind.Petal, petals, false, 7f);
        }

        /// The haiba meter as a line of lamps along the edge of the walls.
        void Leds()
        {
            var all = new List<HaibaMany.Item>(); float gw = _t.GoalWidth * 0.5f + 0.1f; const float Step = 0.25f; var size = new Vector3(0.21f, 0.06f, 0.05f);
            for (float x = -HL + Step; x < HL - 0.1f; x += Step) all.Add(new HaibaMany.Item(new Vector3(x, 1.335f, HW - 0.055f), 1f, Quaternion.identity, Color.white, 0f, size, 0f));
            foreach (float s in new[] { -1f, 1f }) for (float z = gw + Step; z < HW - 0.1f; z += Step) foreach (float e in new[] { -1f, 1f }) all.Add(new HaibaMany.Item(new Vector3(s * (HL - 0.055f), 1.335f, e * z), 1f, Quaternion.Euler(0f, s * 90f, 0f), Color.white, 0f, size, 0f));
            _many.Add(HaibaMany.Kind.Led, all, false, 9f);
        }

        void Laundry(float x, float top, float z, float w)
        {
            var pole = Lit(new Color(0.35f, 0.33f, 0.32f));
            Box(x - w * 0.38f, top + 1.1f, z, 0.06f, 2.2f, 0.06f, pole); Box(x + w * 0.38f, top + 1.1f, z, 0.06f, 2.2f, 0.06f, pole); Box(x, top + 2.15f, z, w * 0.76f, 0.02f, 0.02f, pole, false);
            for (float a = -w * 0.33f; a < w * 0.33f; a += R(0.9f, 1.4f)) { float h = R(0.6f, 1.2f); Box(x + a, top + 2.13f - h / 2f, z, R(0.5f, 0.85f), h, 0.03f, Lit(Color.HSVToRGB(R(0f, 1f), R(0.1f, 0.7f), R(0.7f, 0.95f)))); }
        }

        void Strings()
        {
            Bulbs = Flat(new Color(2.4f, 1.7f, 0.9f)); var cord = Flat(new Color(0.12f, 0.11f, 0.12f)); var parts = new List<CombineInstance>(); var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere); var mesh = ball.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(ball);
            void Rope(Vector3 a, Vector3 b, float sag, int n)
            {
                var prev = a;
                for (int i = 1; i <= n; i++)
                {
                    float u = i / (float)n; var p = Vector3.Lerp(a, b, u) + Vector3.down * (sag * 4f * u * (1f - u));
                    var c = Shape(PrimitiveType.Cube, (p + prev) / 2f, new Vector3(0.02f, 0.02f, (p - prev).magnitude), cord, false, Quaternion.LookRotation(p - prev)); c.name = "Cord";
                    if (i < n) parts.Add(new CombineInstance { mesh = mesh, transform = Matrix4x4.TRS(p + Vector3.down * 0.1f, Quaternion.identity, Vector3.one * 0.15f) });
                    prev = p;
                }
            }
            // Along the far fence and behind the goals: in view, never over the play.
            for (int k = 0; k < 4; k++) Rope(new Vector3(-HL + _t.Length * k / 4f, 4.6f, HW + 0.2f), new Vector3(-HL + _t.Length * (k + 1) / 4f, 4.6f, HW + 0.2f), 0.7f, 12);
            foreach (float s in new[] { -1f, 1f }) for (int k = 0; k < 2; k++) Rope(new Vector3(s * (HL + 0.2f), 4.6f, -HW + _t.Width * k / 2f), new Vector3(s * (HL + 0.2f), 4.6f, -HW + _t.Width * (k + 1) / 2f), 0.7f, 12);
            var all = new Mesh { name = "Bulbs", indexFormat = IndexFormat.UInt32 }; all.CombineMeshes(parts.ToArray());
            var go = new GameObject("Bulbs", typeof(MeshFilter), typeof(MeshRenderer)); go.transform.SetParent(_root, false); go.GetComponent<MeshFilter>().sharedMesh = all; var r = go.GetComponent<MeshRenderer>(); r.sharedMaterial = Bulbs; r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// The neighbours: three steps of them behind the far wall, two behind each goal. Ours mostly to the left, theirs to the right.
        void People()
        {
            var step = Lit(new Color(0.70f, 0.58f, 0.47f)); step.SetFloat("_Set", 1f); step.SetFloat("_Worn", 0.3f); Crowd = _root.gameObject.AddComponent<HaibaCrowd>(); Crowd.Card = _card; Crowd.Sun = Sun; step.SetFloat("_Trim", 2f); var left = new List<Vector4>(); var middle = new List<Vector4>(); var right = new List<Vector4>();
            for (int row = 0; row < 3; row++)
            {
                float y = 0.75f + row * 0.62f, z = HW + 1.35f + row * 0.95f; Box(0f, y - 1.5f, z + 0.1f, _t.Length + 1f, 3f, 0.95f, step);
                for (float x = -HL + 0.3f; x < HL; x += 0.62f) (x < -4f ? left : x > 4f ? right : middle).Add(new Vector4(x, y, z, R(0f, 1f)));
            }
            Crowd.Add(_people, left, Vector3.back, 0.76f, 0.04f); Crowd.Add(_people, middle, Vector3.back, 0.42f, 0.30f); Crowd.Add(_people, right, Vector3.back, 0.06f, 0.72f);
            foreach (float s in new[] { -1f, 1f })
            {
                var end = new List<Vector4>();
                for (int row = 0; row < 2; row++) { float y = 0.75f + row * 0.62f, x = s * (HL + 1.9f + row * 0.95f); Box(x + s * 0.1f, y - 1.5f, 0f, 0.95f, 3f, _t.Width, step); for (float z = -HW + 0.5f; z < HW; z += 0.62f) end.Add(new Vector4(x, y, z, R(0f, 1f))); }
                Crowd.Add(_people, end, new Vector3(-s, 0f, 0f), s < 0f ? 0.78f : 0.05f, s < 0f ? 0.03f : 0.76f);
            }
        }
    }
}
