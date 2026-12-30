using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

namespace LogistiCore.Opening
{
    /// <summary>What the opening is painted from.</summary>
    [Serializable]
    struct OpeningArt
    {
        public Texture2D road;
        public Texture2D truck;
        public Texture2D world;
        public Texture2D letters;
        public Shader paint;
        public Shader plane;

        public bool Complete => road != null && truck != null && world != null && letters != null && paint != null && plane != null;
    }

    /// <summary>
    /// Paints the opening at any moment into <see cref="Canvas"/>. The plane is painted into its own layer with depth, and
    /// what glows gets two small blurred copies; then the canvas is painted from back to front in one go.
    /// </summary>
    sealed class OpeningPicture : IDisposable
    {
        const int Stars = 90;
        const int Sparks = 70;
        const int BurstSparks = 80;
        const float RingStep = 2f;

        static readonly int CanvasId = Shader.PropertyToID("_OpeningCanvas");
        static readonly int PictureId = Shader.PropertyToID("_OpeningPicture");
        static readonly int FromId = Shader.PropertyToID("_OpeningFrom");
        static readonly int ToId = Shader.PropertyToID("_OpeningTo");
        static readonly int StopsId = Shader.PropertyToID("_OpeningStops");
        static readonly int Color0Id = Shader.PropertyToID("_OpeningColor0");
        static readonly int Color1Id = Shader.PropertyToID("_OpeningColor1");
        static readonly int Color2Id = Shader.PropertyToID("_OpeningColor2");
        static readonly int Color3Id = Shader.PropertyToID("_OpeningColor3");
        static readonly int GlobeId = Shader.PropertyToID("_OpeningGlobe");
        static readonly int TexelId = Shader.PropertyToID("_OpeningTexel");
        static readonly int NoseId = Shader.PropertyToID("_PlaneNose");
        static readonly int RoofId = Shader.PropertyToID("_PlaneRoof");
        static readonly int RightId = Shader.PropertyToID("_PlaneRight");
        static readonly int AtId = Shader.PropertyToID("_PlaneAt");
        static readonly int PlaneCanvasId = Shader.PropertyToID("_PlaneCanvas");
        static readonly int GlowId = Shader.PropertyToID("_PlaneGlow");
        static readonly int TintId = Shader.PropertyToID("_PlaneTint");

        static readonly Color Night = Bytes(11, 40, 51);

        /// <summary>The ring's stripes across its width, from side to side: brown edge, asphalt, yellow line, asphalt, dashes…</summary>
        static readonly float[] StripeEdges = { -1.12f, -1f, -0.9f, -0.74f, -0.07f, 0.07f, 0.74f, 0.9f, 1f, 1.12f };
        static readonly Color[] StripeColours =
        {
            Bytes(120, 46, 16), Bytes(240, 138, 44), Bytes(255, 208, 122), Bytes(240, 138, 44), Bytes(240, 138, 44),
            Bytes(240, 138, 44), Bytes(255, 208, 122), Bytes(240, 138, 44), Bytes(120, 46, 16)
        };

        static readonly Color Dash = Bytes(255, 222, 150);
        const int DashStripe = 4;

        readonly OpeningArt _art;
        readonly CommandBuffer _commands = new CommandBuffer { name = "Opening" };
        readonly OpeningSheet _sheet;
        readonly Mesh _plane;
        readonly Material _planeMaterial;
        readonly RenderTexture _canvas;
        readonly RenderTexture _body;
        readonly RenderTexture _shade;
        readonly RenderTexture _truckNear;
        readonly RenderTexture _truckFar;
        readonly RenderTexture _planeNear;
        readonly RenderTexture _planeFar;
        readonly RenderTexture _spareNear;
        readonly RenderTexture _spareFar;
        readonly Matrix4x4 _projection;
        readonly float _width;
        readonly float _height;
        readonly float _unit;

        // The frame being painted.
        float _time;
        OpeningScene _scene;
        OpeningFlight _flight;

        public OpeningPicture(in OpeningArt art, int width, int height)
        {
            _art = art;
            _width = width;
            _height = height;
            _unit = OpeningMotion.Unit(width, height);
            _sheet = new OpeningSheet(art.paint);
            _plane = OpeningPlane.Build();
            _planeMaterial = new Material(art.plane) { hideFlags = HideFlags.HideAndDontSave };
            _canvas = Layer("canvas", width, height, 4, false);
            _body = Layer("plane", width, height, 4, true);
            int nearWidth = Mathf.CeilToInt(width / 4f), nearHeight = Mathf.CeilToInt(height / 4f);
            int farWidth = Mathf.CeilToInt(width / 16f), farHeight = Mathf.CeilToInt(height / 16f);
            _shade = Layer("shade", nearWidth, nearHeight, 1, true);
            _truckNear = Layer("truck near", nearWidth, nearHeight, 1, false);
            _truckFar = Layer("truck far", farWidth, farHeight, 1, false);
            _planeNear = Layer("plane near", nearWidth, nearHeight, 1, false);
            _planeFar = Layer("plane far", farWidth, farHeight, 1, false);
            _spareNear = Layer("spare near", nearWidth, nearHeight, 1, false);
            _spareFar = Layer("spare far", farWidth, farHeight, 1, false);
            _projection = GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(0f, width, height, 0f, -1f, 1f), true);
        }

        public RenderTexture Canvas => _canvas;

        internal bool RanOut => _sheet.RanOut;

        static RenderTexture Layer(string name, int width, int height, int samples, bool depth)
        {
            var layer = new RenderTexture(new RenderTextureDescriptor(width, height)
            {
                graphicsFormat = GraphicsFormat.R8G8B8A8_UNorm,
                depthStencilFormat = depth ? SystemInfo.GetGraphicsFormat(DefaultFormat.DepthStencil) : GraphicsFormat.None,
                msaaSamples = samples,
                useMipMap = false,
                sRGB = false
            })
            {
                name = "Opening " + name,
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            layer.Create();
            return layer;
        }

        public void Dispose()
        {
            _commands.Release();
            _sheet.Dispose();
            OpeningSheet.Release(_plane);
            OpeningSheet.Release(_planeMaterial);
            foreach (var layer in new[] { _canvas, _body, _shade, _truckNear, _truckFar, _planeNear, _planeFar, _spareNear, _spareFar })
            {
                layer.Release();
                OpeningSheet.Release(layer);
            }
        }

        static Color Bytes(float r, float g, float b, float a = 1f) => new Color(r / 255f, g / 255f, b / 255f, a);

        static float Part(float t, float from, float to) => OpeningMotion.Part(t, from, to);
        static float Ease(float t) => OpeningMotion.Ease(t);
        static float Mix(float a, float b, float t) => OpeningMotion.Mix(a, b, t);
        static float Scatter(int index) => OpeningMotion.Scatter(index);

        /// <summary>
        /// Paints one moment. <paramref name="waitAlpha"/> above 0 shows the waiting ring, <paramref name="waitWidth"/>
        /// pixels to the left of the middle (its words are the caller's, <see cref="OpeningView"/>).
        /// </summary>
        public void Render(float time, float waitAlpha = 0f, float waitWidth = 0f)
        {
            _time = time;
            _scene = OpeningMotion.Scene(time, _width, _height);
            _flight = OpeningMotion.Flight(time, _width, _height, _scene);
            _commands.Clear();
            _sheet.Begin(_commands);
            _commands.SetGlobalMatrix(CanvasId, _projection);

            var turn = time - OpeningMotion.Turning;
            var glow = turn > 0f && turn < 0.95f ? Ease(Part(turn, 0f, 0.22f)) * (1f - Ease(Part(turn, 0.5f, 0.92f))) : 0f;
            var truck = turn <= 0f ? 1f : 1f - Ease(Part(turn, 0.15f, 0.33f));
            var body = Ease(Part(turn, 0.11f, 0.27f));
            PaintLayers(turn, glow, truck, body);

            Onto(_canvas);
            _commands.ClearRenderTarget(false, true, Night);
            PaintSky();
            PaintPlanetAndRoad();
            PaintTruckAndPlane(turn, glow, truck, body);
            PaintBurst();
            PaintName();
            if (waitAlpha > 0f)
                PaintWaiting(waitAlpha, waitWidth);

            var dark = 1f - Ease(Part(time, 0f, 0.32f));
            if (dark > 0f)
                Fill(OpeningBlend.Normal, new Color(Night.r, Night.g, Night.b, dark));
            _sheet.End();
            Graphics.ExecuteCommandBuffer(_commands);
        }

        // ---- the layers under the canvas

        /// <summary>Paints into a layer from here on. What was in it is not needed: every layer is cleared or covered whole.</summary>
        void Onto(RenderTexture layer) => _commands.SetRenderTarget(layer, RenderBufferLoadAction.DontCare, RenderBufferStoreAction.Store);

        void PaintLayers(float turn, float glow, float truck, float body)
        {
            if (glow > 0.01f && truck > 0f)
            {
                Onto(_truckNear);
                _commands.ClearRenderTarget(false, true, Color.clear);
                PaintTruck(turn, 1f, OpeningBlend.Normal);
                Blur(_truckNear, _truckFar, 7f, 24f);
            }

            if (!PlaneShows(turn, body))
                return;
            if (turn < 0.95f)
            {
                var open = Part(turn, 0.22f, 0.62f);
                var wings = open <= 0f ? 0f : OpeningMotion.Overshoot(open, 1.35f);
                var colours = turn < 0.4f ? 1.5f : turn > 0.86f ? -9f : Mix(1.35f, -1.4f, Ease(Part(turn, 0.4f, 0.86f)));
                PaintPlane(_flight, wings, 0f, colours, new Color(1f, 0.93f, 0.77f), Color.white);
                if (glow > 0.01f)
                {
                    Copy(_body, _planeNear);
                    Blur(_planeNear, _planeFar, 6f, 22f);
                }

                return;
            }

            if (_time > OpeningMotion.Leaving)
            {
                var lit = 0.85f * Ease(Part(_time, OpeningMotion.Burst - 0.14f, OpeningMotion.Burst + 0.06f));
                PaintPlane(_flight, 1f, lit, -9f, new Color(0.93f, 0.985f, 0.995f), Color.white);
                return;
            }

            var far = Mathf.InverseLerp(1.1f, -1.1f, _flight.At.z);
            var light = 1f - 0.3f * far;
            PaintPlane(_flight, 1f, 0f, -9f, Color.white, new Color(light, light * (1f + 0.02f * far), light * (1f + 0.06f * far)));
            if (ShadowAlpha() <= 0f)
                return;
            var ground = _flight;
            ground.At = _flight.At.normalized * 1.01f;
            SetPlane(ground, 1f, 0f, -9f, Color.white, Color.white, 0f);
            Onto(_shade);
            _commands.ClearRenderTarget(true, true, Color.clear);
            _commands.DrawMesh(_plane, Matrix4x4.identity, _planeMaterial, 0, 2);
            BlurOnce(_shade, _spareNear, 5f * _unit / 4f);
        }

        bool PlaneShows(float turn, float body)
        {
            if (turn < 0.95f)
                return body > 0f;
            if (_time > OpeningMotion.Burst + 0.2f)
                return false;
            return _time > OpeningMotion.Leaving || _flight.Depth >= 0f || !BehindPlanet();
        }

        bool BehindPlanet() => (_flight.Point - _flight.Centre).magnitude < _flight.Radius * 0.6f;

        float ShadowAlpha() => _time > OpeningMotion.Leaving || _flight.Depth < 0f
            ? 0f
            : 0.34f * Part(_flight.At.z, 0.25f, 0.8f) * Ease(Part(_time, 2.1f, 2.3f));

        void PaintPlane(in OpeningFlight flight, float wings, float lit, float colours, Color glow, Color tint)
        {
            var size = flight.HalfLength * flight.Radius * OpeningMotion.EyeDistance / Mathf.Max(0.3f, OpeningMotion.EyeDistance - flight.At.z);
            SetPlane(flight, wings, lit, colours, glow, tint, Mathf.Clamp(size * 0.0095f, 0.35f * _unit, 1.7f * _unit) / flight.Radius);
            Onto(_body);
            _commands.ClearRenderTarget(true, true, Color.clear);
            _commands.DrawMesh(_plane, Matrix4x4.identity, _planeMaterial, 0, 0);
            _commands.DrawMesh(_plane, Matrix4x4.identity, _planeMaterial, 0, 1);
        }

        void SetPlane(in OpeningFlight flight, float wings, float lit, float colours, Color glow, Color tint, float line)
        {
            var nose = flight.Nose.normalized;
            var right = Vector3.Cross(nose, flight.Roof).normalized;
            var roof = Vector3.Cross(right, nose);
            _commands.SetGlobalVector(NoseId, new Vector4(nose.x, nose.y, nose.z, flight.HalfLength));
            _commands.SetGlobalVector(RoofId, new Vector4(roof.x, roof.y, roof.z, wings));
            _commands.SetGlobalVector(RightId, new Vector4(right.x, right.y, right.z, line));
            _commands.SetGlobalVector(AtId, flight.At);
            _commands.SetGlobalVector(PlaneCanvasId, new Vector4(flight.Centre.x, flight.Centre.y, flight.Radius, OpeningMotion.EyeDistance));
            _commands.SetGlobalVector(GlowId, new Vector4(glow.r, glow.g, glow.b, lit));
            _commands.SetGlobalVector(TintId, new Vector4(tint.r, tint.g, tint.b, colours));
        }

        /// <summary>A quarter-size copy.</summary>
        void Copy(RenderTexture from, RenderTexture to)
        {
            Onto(to);
            _commands.SetGlobalTexture(PictureId, from);
            _commands.SetGlobalVector(TexelId, new Vector4(1f / from.width, 1f / from.height, 0f, 0f));
            _sheet.Whole(_width, _height, Color.white);
            _sheet.Draw(OpeningBlend.Normal, OpeningPass.Shrink);
        }

        /// <summary>Two glows of one quarter-size layer, their widths in canvas units.</summary>
        void Blur(RenderTexture near, RenderTexture far, float nearWidth, float farWidth)
        {
            Copy(near, far);
            BlurOnce(near, _spareNear, nearWidth * _unit / 4f);
            BlurOnce(far, _spareFar, farWidth * _unit / 16f);
        }

        void BlurOnce(RenderTexture layer, RenderTexture spare, float width)
        {
            for (var i = 0; i < 2; i++)
            {
                Onto(i == 0 ? spare : layer);
                _commands.SetGlobalTexture(PictureId, i == 0 ? layer : spare);
                _commands.SetGlobalVector(TexelId, new Vector4(i == 0 ? 1f / layer.width : 0f, i == 0 ? 0f : 1f / layer.height, width, 0f));
                _sheet.Whole(_width, _height, Color.white);
                _sheet.Draw(OpeningBlend.Normal, OpeningPass.Blur);
            }
        }

        // ---- the canvas

        void Fill(OpeningBlend blend, Color colour)
        {
            _sheet.Whole(_width, _height, colour);
            _sheet.Draw(blend, OpeningPass.Flat);
        }

        /// <summary>A small round spot with a clean edge.</summary>
        void Dot(Vector2 at, float radius, Color colour) => _sheet.Disc(at, radius + 0.5f, radius + 0.5f, colour);

        void ShowLayer(RenderTexture layer, OpeningBlend blend, float alpha, bool onPlanet = false)
        {
            if (alpha <= 0.01f)
                return;
            _commands.SetGlobalTexture(PictureId, layer);
            if (onPlanet)
                _commands.SetGlobalVector(ToId, new Vector4(_scene.Planet.x, _scene.Planet.y, _scene.PlanetRadius, 0f));
            var inside = new Vector4(0f, 0f, 0f, onPlanet ? 1f : 0f);
            _sheet.Quad(new Vector2(0f, 0f), new Vector2(_width, 0f), new Vector2(_width, _height), new Vector2(0f, _height),
                new Color(1f, 1f, 1f, alpha), new Vector4(0f, 1f) + inside, new Vector4(1f, 1f) + inside, new Vector4(1f, 0f) + inside, inside);
            _sheet.Draw(blend, OpeningPass.Layer);
        }

        /// <summary>A radial gradient over a rectangle, from one circle (x, y, radius) to another.</summary>
        void Gradient(OpeningBlend blend, Vector3 from, Vector3 to, float stop1, float stop2, Color c0, Color c1, Color c2, Color c3, float alpha, Rect area)
        {
            _commands.SetGlobalVector(FromId, from);
            _commands.SetGlobalVector(ToId, to);
            _commands.SetGlobalVector(StopsId, new Vector4(stop1, stop2, 0f, 0f));
            _commands.SetGlobalVector(Color0Id, c0);
            _commands.SetGlobalVector(Color1Id, c1);
            _commands.SetGlobalVector(Color2Id, c2);
            _commands.SetGlobalVector(Color3Id, c3);
            _sheet.Quad(new Vector2(area.xMin, area.yMin), new Vector2(area.xMax, area.yMin), new Vector2(area.xMax, area.yMax),
                new Vector2(area.xMin, area.yMax), new Color(1f, 1f, 1f, alpha), default, default, default, default);
            _sheet.Draw(blend, OpeningPass.Gradient);
        }

        Rect Everything => new Rect(0f, 0f, _width, _height);

        void PaintSky()
        {
            var sky = Ease(Part(_time, OpeningMotion.TakeOff, OpeningMotion.Orbiting));
            if (sky < 1f)
            {
                Color edge = Bytes(11, 40, 51), middle = Bytes(19, 70, 79);
                Gradient(OpeningBlend.Normal, new Vector3(_width * 0.5f, _height * 0.48f, 0f), new Vector3(_width * 0.5f, _height * 0.5f, _width * 0.66f),
                    0.5f, 0.75f, Bytes(26, 98, 102), middle, Color.Lerp(middle, edge, 0.5f), edge, 1f, Everything);
            }

            if (sky <= 0f)
                return;
            Color deep = Bytes(6, 23, 34), half = Bytes(11, 42, 58);
            Gradient(OpeningBlend.Normal, new Vector3(_width * 0.5f, _height * 0.55f, 0f), new Vector3(_width * 0.5f, _height * 0.55f, _width * 0.7f),
                0.5f, 0.75f, Bytes(17, 66, 80), half, Color.Lerp(half, deep, 0.5f), deep, sky, Everything);
            var spread = 1.05f * (1f + 0.5f * (1f - sky));
            for (var i = 0; i < Stars; i++)
            {
                var at = new Vector2((Scatter(i) - 0.5f) * _width * spread + _width / 2f, (Scatter(i + 90) - 0.5f) * _height * spread + _height / 2f);
                var radius = (0.5f + 1.1f * Scatter(i + 180)) * _unit;
                Dot(at, radius, Bytes(207, 234, 242, sky * (0.15f + 0.55f * Scatter(i + 300))));
            }

            _sheet.Draw(OpeningBlend.Normal, OpeningPass.Dot);
        }

        void PaintPlanetAndRoad()
        {
            var shown = Ease(Part(_time, OpeningMotion.TakeOff, OpeningMotion.TakeOff + 0.5f));
            var tilt = Mix(OpeningMotion.RingTilt, OpeningMotion.RingTiltAtEnd, _scene.Naming);
            var closing = Part(_time, OpeningMotion.Leaving + 0.04f, OpeningMotion.Leaving + 0.3f);
            const float ringFrom = 36f;
            var ringTo = _time < OpeningMotion.Orbiting - 0.42f ? ringFrom
                : _time > OpeningMotion.Leaving ? 338f + 58f * Ease(Part(_time, OpeningMotion.Leaving - 0.04f, OpeningMotion.Leaving + 0.3f))
                : Mathf.Max(ringFrom, OpeningMotion.OrbitAngle(_time) - 13f);

            if (shown > 0f)
            {
                PaintRing(ringFrom, ringTo, closing, tilt, false, shown);
                if (_time > OpeningMotion.TakeOff + 0.5f && _flight.Depth < 0f)
                    PaintFlying();
                PaintGlobe(shown);
            }

            PaintLetterRoad(shown);
            PaintRing(ringFrom, ringTo, closing, tilt, true, Ease(Part(_time, OpeningMotion.Orbiting - 0.4f, OpeningMotion.Orbiting - 0.1f)));
        }

        void PaintGlobe(float alpha)
        {
            var light = Mix(1f, 0.8f, _scene.Naming);
            var c = _scene.Planet;
            var r = _scene.PlanetRadius;
            Color none = Bytes(60, 160, 190, 0f), mid = Bytes(80, 190, 210, 0.2f * light);
            Gradient(OpeningBlend.Normal, new Vector3(c.x - r * 0.1f, c.y - r * 0.12f, r * 0.92f), new Vector3(c.x - r * 0.04f, c.y - r * 0.05f, r * 1.22f),
                0.35f, 0.7f, Bytes(110, 220, 230, 0.6f * light), mid, Color.Lerp(mid, none, 0.35f / 0.65f), none, alpha,
                Rect.MinMaxRect(c.x - r * 1.3f, c.y - r * 1.3f, c.x + r * 1.3f, c.y + r * 1.3f));

            _commands.SetGlobalTexture(PictureId, _art.world);
            _commands.SetGlobalVector(GlobeId, new Vector4(r, (-18f + _time * 17f) / 360f, light, alpha));
            var edge = 1f + 2f / r;
            var half = r * edge;
            _sheet.Quad(c + new Vector2(-half, -half), c + new Vector2(half, -half), c + new Vector2(half, half), c + new Vector2(-half, half), Color.white,
                new Vector4(-edge, edge), new Vector4(edge, edge), new Vector4(edge, -edge), new Vector4(-edge, -edge));
            _sheet.Draw(OpeningBlend.Normal, OpeningPass.Globe);
        }

        /// <summary>The road round the planet: the half behind it, or the half in front.</summary>
        void PaintRing(float from, float to, float closing, float tilt, bool front, float alpha)
        {
            if (to <= from || alpha <= 0f)
                return;

            Vector2 Point(float degrees, float side, out float light)
            {
                var p = OpeningMotion.Ring(degrees, side, tilt);
                light = 0.6f + 0.4f * Part(p.z, -1f, 1f);
                var s = OpeningMotion.EyeDistance / (OpeningMotion.EyeDistance - p.z);
                return new Vector2(_scene.Planet.x + p.x * _scene.PlanetRadius * s, _scene.Planet.y - p.y * _scene.PlanetRadius * s);
            }

            float Half(float degrees) => 0.115f * Mathf.Min(1f, (degrees - from) / 26f + 0.05f + closing);

            for (var a = from; a < to; a += RingStep)
            {
                var middle = a + RingStep / 2f;
                if (OpeningMotion.Ring(middle, 0f, tilt).z >= 0f != front)
                    continue;
                var b = Mathf.Min(to, a + RingStep);
                float wa = Half(a), wb = Half(b);
                var a0 = Point(a, StripeEdges[0] * wa, out var la);
                var b0 = Point(b, StripeEdges[0] * wb, out var lb);
                for (var i = 0; i < StripeColours.Length; i++)
                {
                    var a1 = Point(a, StripeEdges[i + 1] * wa, out _);
                    var b1 = Point(b, StripeEdges[i + 1] * wb, out _);
                    var colour = i == DashStripe && (int)(middle / 8f) % 2 != 0 ? Dash : StripeColours[i];
                    var ca = new Color(colour.r * la, colour.g * la, colour.b * la, alpha);
                    var cb = new Color(colour.r * lb, colour.g * lb, colour.b * lb, alpha);
                    var first = _sheet.Corner(a0, ca);
                    _sheet.Corner(b0, cb);
                    _sheet.Corner(b1, cb);
                    _sheet.Corner(a1, ca);
                    _sheet.Face(first, first + 1, first + 2);
                    _sheet.Face(first, first + 2, first + 3);
                    a0 = a1;
                    b0 = b1;
                }
            }

            _sheet.Draw(OpeningBlend.Normal, OpeningPass.Flat);
        }

        /// <summary>The L and its road; it shrinks to a point of the planet.</summary>
        void PaintLetterRoad(float planet)
        {
            var alpha = 1f - Ease(Part(_time, OpeningMotion.Orbiting - 0.42f, OpeningMotion.Orbiting - 0.06f));
            if (alpha <= 0f)
                return;
            var placing = OpeningPlacing.On(_scene);
            if (planet < 1f)
            {
                _sheet.Disc(placing.Put(new Vector2(470f, 902f)), 420f * placing.Scale, 160f * placing.Scale, Bytes(4, 20, 26, 0.5f * alpha * (1f - planet)));
                _sheet.Draw(OpeningBlend.Normal, OpeningPass.Glow);
            }

            _commands.SetGlobalTexture(PictureId, _art.road);
            OpeningRoad.Paint(_sheet, placing, 790f * Ease(Part(_time, 0.36f, 1.02f)), alpha);
            _sheet.Draw(OpeningBlend.Normal, OpeningPass.Picture);
        }

        // ---- the truck, the change and the plane

        void PaintTruckAndPlane(float turn, float glow, float truck, float body)
        {
            if (turn <= 0f)
            {
                PaintTruck(turn, 1f, OpeningBlend.Normal);
                return;
            }

            if (turn >= 0.95f)
            {
                if (_flight.Depth >= 0f)
                    PaintFlying();
                return;
            }

            if (glow > 0f)
            {
                // A warm breath of light behind everything.
                var r = 330f * Mathf.Max(_scene.RoadScale, 0.3f * _scene.NearScale);
                var p = _flight.Point;
                var none = Bytes(255, 170, 80, 0f);
                var mid = Bytes(255, 176, 90, 0.16f * glow);
                Gradient(OpeningBlend.Normal, new Vector3(p.x, p.y, 0f), new Vector3(p.x, p.y, r), 0.5f, 0.75f,
                    Bytes(255, 200, 120, 0.5f * glow), mid, Color.Lerp(mid, none, 0.5f), none, 1f, Rect.MinMaxRect(p.x - r, p.y - r, p.x + r, p.y + r));
            }

            if (truck > 0f)
            {
                PaintTruck(turn, truck, turn > 0.16f ? OpeningBlend.Screen : OpeningBlend.Normal);
                ShowLayer(_truckNear, OpeningBlend.Add, 0.22f * glow * truck);
                ShowLayer(_truckFar, OpeningBlend.Add, 0.3f * glow * truck);
            }

            if (body > 0f)
            {
                ShowLayer(_body, OpeningBlend.Normal, body);
                ShowLayer(_planeNear, OpeningBlend.Add, 0.24f * glow * body);
                ShowLayer(_planeFar, OpeningBlend.Add, 0.34f * glow * body);
            }

            PaintSparks(turn);
        }

        static readonly Vector2 RoadWay = new Vector2(Mathf.Cos(20f * Mathf.Deg2Rad), Mathf.Sin(20f * Mathf.Deg2Rad));

        /// <summary>The truck; from the change on, light runs over it from the front and it folds into a body.</summary>
        void PaintTruck(float turn, float alpha, OpeningBlend blend)
        {
            var s = OpeningMotion.Drive(_time);
            var placing = OpeningPlacing.On(_scene);
            var from = Vector2.zero;
            var along = Vector2.zero;
            var swept = turn > 0f;
            var ground = 1f;
            if (swept)
            {
                var k = _scene.RoadScale;
                var middle = placing.Put(OpeningTruck.Middle(s));
                var fold = Ease(Part(turn, 0.08f, 0.33f));
                var line = Mix(330f, -430f, Part(turn, 0f, 0.27f));
                placing = placing.Squashed(middle, RoadWay, Mix(1f, 0.76f, fold), Mix(1f, 0.34f, fold));
                from = middle + RoadWay * ((line - 110f) * k);
                along = RoadWay / (220f * k);
                ground = alpha * (1f - Ease(Part(turn, 0f, 0.16f)));
            }

            if (ground > 0f)
                OpeningTruck.PaintGround(_sheet, s, placing, ground);
            _commands.SetGlobalTexture(PictureId, _art.truck);
            OpeningTruck.Paint(_sheet, s, placing, alpha, swept, from, along);
            _sheet.Draw(blend, OpeningPass.Picture);
            if (ground > 0f)
                OpeningTruck.PaintLamps(_sheet, s, placing, ground);
        }

        /// <summary>Sparks shaken off the body.</summary>
        void PaintSparks(float turn)
        {
            for (var i = 0; i < Sparks; i++)
            {
                var born = 0.04f + 0.5f * Scatter(i + 400);
                var q = (turn - born) / (0.3f + 0.4f * Scatter(i + 430));
                if (q <= 0f || q >= 1f)
                    continue;
                var then = OpeningMotion.Flight(OpeningMotion.Turning + born, _width, _height);
                var half = then.Length * 0.5f;
                var along = (Scatter(i + 460) - 0.5f) * 2f * half;
                var across = (Scatter(i + 490) - 0.5f) * half * 0.62f;
                var e = OpeningMotion.EaseOut(q);
                var at = then.Point + RoadWay * (along - half * 0.55f * e * (0.4f + Scatter(i + 520))) + new Vector2(RoadWay.y, -RoadWay.x) * across;
                at.y -= half * 0.28f * e * Scatter(i + 550);
                var radius = (0.8f + 1.7f * Scatter(i + 580)) * _unit * (1f - q * 0.7f);
                Dot(at, radius, Bytes(255, 200f + 40f * Scatter(i), 130f + 80f * Scatter(i + 3), 0.9f * (1f - q)));
            }

            _sheet.Draw(OpeningBlend.Add, OpeningPass.Dot);
        }

        void PaintFlying()
        {
            if (_time > OpeningMotion.Burst + 0.2f)
                return;
            if (_time > OpeningMotion.Leaving)
            {
                PaintTrails();
                ShowLayer(_body, OpeningBlend.Normal, 1f - Ease(Part(_time, OpeningMotion.Burst - 0.04f, OpeningMotion.Burst + 0.2f)));
                return;
            }

            if (_flight.Depth < 0f && BehindPlanet())
                return;
            ShowLayer(_shade, OpeningBlend.Normal, ShadowAlpha(), true);
            PaintTrails();
            ShowLayer(_body, OpeningBlend.Normal, 1f);
        }

        /// <summary>Two thin threads of light from the wing tips.</summary>
        void PaintTrails()
        {
            const int parts = 16;
            const float seconds = 0.2f;
            if (_time > OpeningMotion.Burst - 0.06f)
                return;
            for (var side = -1f; side <= 1f; side += 2f)
            {
                var wing = new Vector3(-0.42f, 0.1f, 0.97f * side);
                var last = _flight.On(wing);
                var before = -1;
                for (var i = 1; i <= parts; i++)
                {
                    var t = _time - seconds * i / parts;
                    if (t < 2.02f)
                        break;
                    var then = OpeningMotion.Flight(t, _width, _height);
                    if (then.Depth < 0f != _flight.Depth < 0f || (t > OpeningMotion.Leaving != _time > OpeningMotion.Leaving && _flight.Depth < 0f))
                        break;
                    var point = then.On(wing);
                    var way = point - last;
                    if (way.sqrMagnitude < 1e-6f)
                        continue;
                    way.Normalize();
                    var across = new Vector2(-way.y, way.x);
                    if (before < 0)
                        before = Edge(last, across, _flight.Length, 0f);
                    var now = Edge(point, across, then.Length, i / (float)parts);
                    _sheet.Face(before, before + 1, now + 1);
                    _sheet.Face(before, now + 1, now);
                    before = now;
                    last = point;
                }
            }

            _sheet.Draw(OpeningBlend.Add, OpeningPass.Flat);

            int Edge(Vector2 point, Vector2 across, float length, float age)
            {
                var half = (Mathf.Min(5f, 0.9f + 0.012f * length / _unit) * _unit * (1f - age) + 0.3f) / 2f;
                var colour = Bytes(214, 246, 250, 0.5f * Mathf.Pow(1f - age, 1.5f));
                var first = _sheet.Corner(point - across * half, colour);
                _sheet.Corner(point + across * half, colour);
                return first;
            }
        }

        // ---- the name

        Vector2 NameSpot => new Vector2(_width / 2f, _height * 0.36f);

        void PaintBurst()
        {
            var since = _time - OpeningMotion.Burst;
            if (since > -0.2f && since < 1.1f)
            {
                var c = NameSpot;
                var f = since < 0f ? Ease(Part(since, -0.2f, 0.02f)) : 1f - Ease(Part(since, 0f, 0.8f));
                var r = _width * Mix(0.3f, 0.85f, OpeningMotion.EaseOut(Part(since, -0.3f, 0.5f)));
                Gradient(OpeningBlend.Screen, new Vector3(c.x, c.y, 0f), new Vector3(c.x, c.y, r), 0.22f, 0.55f,
                    Bytes(255, 252, 240, f), Bytes(206, 247, 248, 0.85f * f), Bytes(84, 204, 220, 0.5f * f), Bytes(20, 110, 140, 0f), 1f, Everything);
                var wash = 0.5f * (since < 0f ? Ease(Part(since, -0.16f, 0.02f)) : 1f - Ease(Part(since, 0.02f, 0.4f)));
                if (wash > 0f)
                    Fill(OpeningBlend.Screen, Bytes(120, 226, 236, wash));
            }

            if (since <= -0.04f || since >= 1.4f)
                return;
            var middle = NameSpot;
            var grow = OpeningMotion.EaseOut(Part(since, 0f, 0.8f));
            if (grow < 1f)
            {
                const int parts = 96;
                var half = (7f * _unit * (1f - grow) + 0.5f) / 2f;
                var size = new Vector2(_width * 0.62f * grow, _width * 0.3f * grow);
                var colour = Bytes(255, 214, 140, 0.5f * (1f - grow));
                var before = -1;
                for (var i = 0; i <= parts; i++)
                {
                    var a = i * 2f * Mathf.PI / parts;
                    var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    var across = new Vector2(way.x * size.y, way.y * size.x).normalized;
                    var point = middle + Vector2.Scale(way, size);
                    var now = _sheet.Corner(point - across * half, colour);
                    _sheet.Corner(point + across * half, colour);
                    if (before >= 0)
                    {
                        _sheet.Face(before, before + 1, now + 1);
                        _sheet.Face(before, now + 1, now);
                    }

                    before = now;
                }

                _sheet.Draw(OpeningBlend.Add, OpeningPass.Flat);
            }

            for (var i = 0; i < BurstSparks; i++)
            {
                var a = Scatter(i) * 6.283f;
                var reach = (0.18f + 0.5f * Scatter(i + 11)) * _width;
                var p = Part(since, 0f, 0.55f + 0.75f * Scatter(i + 23));
                if (p >= 1f)
                    continue;
                var e = OpeningMotion.EaseOut(p);
                var radius = (1.1f + 2.4f * Scatter(i + 37)) * _unit * (1f - p);
                Dot(middle + new Vector2(Mathf.Cos(a) * reach * e, Mathf.Sin(a) * reach * 0.62f * e + 60f * _unit * p * p), radius, Bytes(255, 190f + 50f * Scatter(i + 5), 110f + 80f * Scatter(i + 7), 1f - p));
            }

            _sheet.Draw(OpeningBlend.Add, OpeningPass.Dot);
        }

        void PaintName()
        {
            var since = _time - OpeningMotion.Burst;
            if (since <= -0.04f)
                return;
            const float spacing = 0.004f;
            var name = OpeningLetters.Name;
            var centre = NameSpot;
            var wide = OpeningLetters.Width(name, spacing);
            var size = 500f * _unit / (wide + spacing);
            var baseLine = centre.y + size * 0.26f;
            var x = centre.x - wide * size / 2f;
            Color white = Bytes(246, 250, 252), turquoise = Bytes(127, 210, 228);
            _commands.SetGlobalTexture(PictureId, _art.letters);
            for (var i = 0; i < name.Length; i++)
            {
                var from = -0.04f + Mathf.Abs(i - 5) * 0.012f;
                var p = Part(since, from, from + 0.6f);
                var advance = name[i].Advance * size;
                if (p > 0f)
                {
                    // Every letter comes out of the light's middle and goes a little past its place.
                    var e = Mix(0.4f, 1f, OpeningMotion.Overshoot(p, 1.05f));
                    var at = new Vector2(Mix(centre.x, x + advance / 2f, e), Mix(centre.y, baseLine - size * 0.36f, e));
                    var colour = i < OpeningLetters.LeadLetters ? white : turquoise;
                    colour.a = Ease(Mathf.Min(1f, p * 3.4f));
                    Letter(name[i], at + new Vector2(-advance / 2f, size * 0.36f) * e, size * e, colour);
                }

                x += advance + spacing * size;
            }

            var shown = OpeningMotion.EaseOut(Part(since, 0.46f, 1.05f));
            if (shown > 0f)
            {
                var line = OpeningLetters.Line;
                var small = 17.5f * _unit;
                var gap = Mix(9f, 4.6f, shown) * _unit;
                var colour = Bytes(255, 196, 119, shown * 0.92f);
                x = centre.x - OpeningLetters.Width(line, gap / small) * small / 2f;
                for (var i = 0; i < line.Length; i++)
                {
                    Letter(line[i], new Vector2(x, baseLine + 46f * _unit), small, colour);
                    x += line[i].Advance * small + gap;
                }
            }

            _sheet.Draw(OpeningBlend.Normal, OpeningPass.Letter);
        }

        void Letter(in OpeningLetters.Glyph glyph, Vector2 start, float size, Color colour)
        {
            if (glyph.Uv.width <= 0f)
                return;
            var min = start + glyph.Offset * size;
            var max = min + glyph.Size * size;
            var uv = glyph.Uv;
            _sheet.Quad(min, new Vector2(max.x, min.y), max, new Vector2(min.x, max.y), colour,
                new Vector4(uv.xMin, uv.yMax), new Vector4(uv.xMax, uv.yMax), new Vector4(uv.xMax, uv.yMin), new Vector4(uv.xMin, uv.yMin));
        }

        /// <summary>Where the waiting line stands, from the top of the canvas.</summary>
        public const float WaitHeight = 0.9f;

        void PaintWaiting(float alpha, float offset)
        {
            var c = new Vector2(_width / 2f - offset, _height * WaitHeight);
            // A soft dark breath behind the words: the planet turns bright land and lights under them.
            var half = new Vector2(offset + 34f * _unit, 24f * _unit);
            var m = new Vector2(_width / 2f, c.y);
            var shade = Bytes(6, 23, 34, 0.55f * alpha);
            _sheet.SoftQuad(m - half, m + new Vector2(half.x, -half.y), m + half, m + new Vector2(-half.x, half.y), 0.3f, 0.5f, shade, shade.a);
            _sheet.Draw(OpeningBlend.Normal, OpeningPass.Soft);
            var turn = _time * 5.2f;
            Arc(c, 0f, 2f * Mathf.PI, 40, Bytes(246, 250, 252, 0.28f * alpha));
            Arc(c, turn, 1.7f, 16, Bytes(255, 183, 101, alpha));
            _sheet.Draw(OpeningBlend.Normal, OpeningPass.Flat);
        }

        void Arc(Vector2 centre, float from, float length, int parts, Color colour)
        {
            float inner = 6.8f * _unit, outer = 9.2f * _unit;
            var before = -1;
            for (var i = 0; i <= parts; i++)
            {
                var a = from + length * i / parts;
                var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                var now = _sheet.Corner(centre + way * inner, colour);
                _sheet.Corner(centre + way * outer, colour);
                if (before >= 0)
                {
                    _sheet.Face(before, before + 1, now + 1);
                    _sheet.Face(before, now + 1, now);
                }

                before = now;
            }
        }
    }
}
