// The cab as its driver sees it (the Fleet screen's drivers): the wheel, two lit dials, the road on a small screen, the
// company's cap on the dash and a blue bead swinging from the roof. What lies outside is the land or the yard.
// Cabin space: the driver's eye at the origin, +z ahead, +x towards the other seat.

// Included twice: first the shapes, then (CABIN_SURFACES) what they are made of.
#ifndef CABIN_SURFACES

#define M_DASH 140
#define M_HOOD 141
#define M_DIAL 142
#define M_SCREEN 143
#define M_RIMWHEEL 144
#define M_BEAD 145
#define M_CORD 146
#define M_CAPCLOTH 147
#define M_TRIM 148
#define M_VENT 149
#define M_PILLAR 150
#define M_HUB 151

#define WHEEL_AT float3(0.0, -0.545, 0.53)
#define WHEEL_TILT 0.98
#define SCREEN_AT float3(0.435, -0.435, 0.80)
#define BEAD_AT float3(0.34, -0.050, 0.88)
#define CAP_AT float3(0.63, -0.385, 1.10)

// The wheel's own space: y along its shaft towards the driver, z towards its top.
float3 WheelSpace(float3 c)
{
    float3 w = c - WHEEL_AT;
    w.yz = Rot(w.yz, WHEEL_TILT);
    return w;
}

float3 ScreenSpace(float3 c)
{
    float3 s = c - SCREEN_AT;
    s.xz = Rot(s.xz, 0.42);
    s.yz = Rot(s.yz, -0.16);
    return s;
}

float2 Cabin(float3 p)
{
    float3 c = p - _CamPos.xyz;
    float bound = Box(c - float3(0.3, 0.0, 0.7), float3(2.0, 1.4, 1.25), 0.0);
    if (bound > 0.5)
        return float2(bound, M_DASH);

    // --- The dash: a long soft shelf that falls towards the knees, bowed round the driver. ---
    float bow = 0.10 * c.x * c.x;
    float3 d = float3(c.x - 0.35, c.y, c.z - bow);
    float shelf = Box(d - float3(0, -0.60, 1.20), float3(1.55, 0.17, 0.42), 0.09);
    float knee = Box(d - float3(0, -0.90, 1.10), float3(1.55, 0.30, 0.26), 0.08);
    float dash = Smin(shelf, knee, 0.10);
    float2 r = float2(dash, M_DASH);
    // A thin line of the company's cyan along its edge.
    r = Nearer(r, float2(max(Box(d - float3(0, -0.545, 0.782), float3(1.50, 0.0026, 0.010), 0.002), 0.30 - abs(c.x)), M_TRIM));

    // --- The hood over the dials. ---
    float3 h = (c - float3(0, -0.375, 0.80)) / 1.16;
    float hood = Smax(Box(h, float3(0.265, 0.105, 0.10), 0.075), -Box(h - float3(0, -0.012, -0.07), float3(0.235, 0.078, 0.10), 0.055), 0.012);
    r = Nearer(r, float2(hood * 1.16, M_HOOD));
    r = Nearer(r, float2(Box(h - float3(0, -0.012, 0.025), float3(0.235, 0.080, 0.012), 0.01), M_DIAL));
    float ring = abs(length(float2(abs(h.x) - 0.125, h.y + 0.012)) - 0.074) - 0.004;
    r = Nearer(r, float2(max(ring, abs(h.z - 0.005) - 0.012), M_CHROME));

    // --- Round vents. ---
    float3 v = float3(abs(c.x - 0.435) - 0.215, c.y + 0.50, c.z - 0.79 - bow);
    float vent = CylinderX(v.zxy, 0.048, 0.03, 0.01);
    r = Nearer(r, float2(vent, M_VENT));

    // --- The small screen between the seats. ---
    float3 s = ScreenSpace(c);
    r = Nearer(r, float2(Box(s, float3(0.128, 0.086, 0.012), 0.012), M_HOOD));
    r = Nearer(r, float2(Box(s - float3(0, 0, -0.008), float3(0.118, 0.076, 0.007), 0.004), M_SCREEN));
    r = Nearer(r, float2(Capsule(c, SCREEN_AT + float3(0, -0.05, 0.02), SCREEN_AT + float3(0.0, -0.13, 0.10), 0.016), M_HOOD));

    // --- The wheel: a leather rim, three spokes, the horn's cap. ---
    float3 w = WheelSpace(c);
    float around = length(w.xz);
    float rim = length(float2(around - 0.235, w.y)) - 0.0175;
    r = Nearer(r, float2(rim, M_RIMWHEEL));
    float3 k = float3(abs(w.x), w.y, w.z);
    float spokes = Box(k - float3(0.14, -0.012, 0.012 - 0.03 * k.x), float3(0.095, 0.009, 0.030), 0.008);
    spokes = min(spokes, Box(w - float3(0, -0.012, -0.15), float3(0.028, 0.009, 0.085), 0.008));
    r = Nearer(r, float2(spokes, M_HUB));
    r = Nearer(r, float2(Extrude(Rect(w.xz - float2(0, -0.005), float2(0.080, 0.066), 0.04), w.y + 0.006, 0.026, 0.012), M_RIMWHEEL));
    r = Nearer(r, float2(Extrude(abs(length(w.xz) - 0.030) - 0.003, w.y - 0.021, 0.0025, 0.001), M_TRIM));
    // Stalks behind it.
    r = Nearer(r, float2(Capsule(c, float3(0.05, -0.55, 0.66), float3(0.225, -0.505, 0.66), 0.0085), M_HOOD));
    r = Nearer(r, float2(Capsule(c, float3(-0.05, -0.55, 0.66), float3(-0.225, -0.505, 0.66), 0.0085), M_HOOD));

    // --- The cab round the windscreen: posts, the roof's edge, the door. ---
    float2 lean = float2(c.x + 0.98 + 0.16 * (c.y + 0.4), c.z - 1.28 + 0.42 * (c.y + 0.4));
    float posts = Rect(Rot(lean, 0.5), float2(0.050, 0.085), 0.03);
    float2 other = float2(c.x - 1.68 - 0.16 * (c.y + 0.4), c.z - 1.28 + 0.42 * (c.y + 0.4));
    posts = min(posts, Rect(Rot(other, -0.5), float2(0.050, 0.085), 0.03));
    posts = max(posts, -0.60 - c.y);
    r = Nearer(r, float2(posts * 0.85, M_PILLAR));
    r = Nearer(r, float2(Box(c - float3(0.35, 0.72, 0.60), float3(1.6, 0.10, 0.60), 0.08), M_PILLAR));
    r = Nearer(r, float2(Box(c - float3(-1.10, -0.95, 0.55), float3(0.07, 0.55, 1.0), 0.05), M_HOOD));
    // The wipers at rest.
    r = Nearer(r, float2(Capsule(c, float3(-0.25, -0.40, 1.72), float3(0.55, -0.355, 1.70), 0.008), M_HOOD));
    r = Nearer(r, float2(Capsule(c, float3(0.70, -0.40, 1.72), float3(1.45, -0.355, 1.70), 0.008), M_HOOD));

    // --- The blue bead against the evil eye, on its cord. ---
    float3 b = c - BEAD_AT;
    b.xy = Rot(b.xy, 0.10);
    float bead = Extrude(length(b.xy) - 0.040, b.z, 0.0085, 0.007);
    r = Nearer(r, float2(bead, M_BEAD));
    float cord = Capsule(b, float3(0, 0.038, 0), float3(0, 0.75, 0), 0.0026);
    float knots = length(float3(b.x, b.y - 0.062 - 0.024 * clamp(round((b.y - 0.062) / 0.024), 0.0, 2.0), b.z)) - 0.0095;
    r = Nearer(r, float2(cord, M_CORD));
    r = Nearer(r, float2(knots, M_BEAD));
    float tassel = max(length(b.xz) - 0.006 - 0.10 * (-0.045 - b.y), max(b.y + 0.045, -0.115 - b.y));
    r = Nearer(r, float2(tassel * 0.9, M_CORD));

    // --- The company's red cap, left on the dash. ---
    float3 q = c - CAP_AT;
    q.xz = Rot(q.xz, 0.75);
    float crown = length(q * float3(1.0, 1.16, 0.95) - float3(0, -0.012, 0)) - 0.098;
    crown = Smax(crown, -(q.y + 0.022), 0.012);
    r = Nearer(r, float2(crown * 0.85, M_CAPCLOTH));
    float3 peak = q - float3(0, -0.014 - 0.9 * q.x * q.x, -0.115);
    r = Nearer(r, float2(max(Extrude(length(peak.xz * float2(0.92, 1.0)) - 0.088, peak.y, 0.0045, 0.003), q.z + 0.045) * 0.75, M_CAPCLOTH));
    r = Nearer(r, float2(length(q - float3(0, 0.082, 0)) - 0.0085, M_CAPCLOTH));
    return r;
}
#else

bool CabinSurface(float3 p, float3 n, int id, inout Surface s)
{
    if (id < M_DASH || id > M_HUB)
        return false;
    float3 c = p - _CamPos.xyz;
    float grain = Noise3(c * 160.0);
    if (id == M_DASH)
    {
        s.albedo = lerp(float3(0.030, 0.036, 0.052), float3(0.060, 0.052, 0.050), smoothstep(-0.62, -0.72, c.y)) * (0.80 + 0.35 * grain);
        // A seam with its stitches.
        float seam = abs(c.z - 0.10 * c.x * c.x - 0.865);
        if (n.y > 0.6 && seam < 0.004)
            s.albedo = frac(c.x * 55.0) < 0.6 ? float3(0.10, 0.34, 0.42) : 0.012;
        s.rough = 0.62;
    }
    else if (id == M_HOOD || id == M_PILLAR) { s.albedo = (id == M_HOOD ? float3(0.022, 0.025, 0.034) : float3(0.050, 0.052, 0.064)) * (0.8 + 0.4 * grain); s.rough = 0.55; }
    else if (id == M_HUB) { s.albedo = 0.05; s.f0 = float3(0.42, 0.44, 0.48); s.rough = 0.3; }
    else if (id == M_TRIM) { s.albedo = float3(0.02, 0.3, 0.42); s.emit = float3(0.03, 0.30, 0.44); }
    else if (id == M_VENT)
    {
        float2 v = float2(abs(c.x - 0.435) - 0.215, c.y + 0.50);
        float a = length(v);
        s.albedo = a > 0.040 ? 0.10 : 0.014;
        s.f0 = a > 0.040 ? 0.40 : 0.04;
        s.rough = 0.35;
        if (a < 0.040 && abs(frac(v.y / 0.013) - 0.5) < 0.14) s.albedo = 0.05;
        if (abs(a - 0.0375) < 0.0016) s.emit = float3(0.04, 0.45, 0.66);
    }
    else if (id == M_RIMWHEEL)
    {
        float3 w = WheelSpace(c);
        s.albedo = float3(0.026, 0.028, 0.036) * (0.75 + 0.5 * grain);
        s.rough = 0.45;
        // Lighter leather at the hands' places.
        float a = abs(atan2(w.x, w.z));
        if (length(w.xz) > 0.2 && abs(a - 1.25) < 0.34)
            s.albedo = float3(0.115, 0.062, 0.034) * (0.75 + 0.5 * grain);
    }
    else if (id == M_DIAL)
    {
        float3 h = (c - float3(0, -0.375, 0.80)) / 1.16;
        s.albedo = 0.006;
        s.rough = 0.2;
        float2 g = float2(abs(h.x) - 0.125, h.y + 0.012);
        if (h.x < 0.0) g.x = -g.x;
        float a = atan2(g.x, g.y);
        float l = length(g);
        float reach = h.x < 0.0 ? 0.55 : -0.35;
        if (l < 0.068 && abs(a) < 2.3)
        {
            float tick = abs(frac(a / 0.46 + 0.5) - 0.5) * 0.46 * l;
            if (l > 0.052 && l < 0.062 && tick < 0.0016) s.emit = float3(1.5, 1.6, 1.7);
            if (l > 0.0635 && a < reach) s.emit = float3(0.10, 1.35, 2.0);
            if (l > 0.0635 && a > 1.9) s.emit = float3(1.8, 0.16, 0.06);
        }

        float needle = dot(g, float2(cos(reach), -sin(reach)));
        float along = dot(g, float2(sin(reach), cos(reach)));
        if (abs(needle) < 0.0017 && along > -0.008 && along < 0.055) s.emit = float3(2.6, 0.85, 0.20);
        if (l < 0.008) s.emit = 0.02;
        // Between the two: gear and speed as little bars.
        if (abs(h.x) < 0.030 && abs(h.y + 0.012) < 0.042)
        {
            float row = frac((h.y + 0.054) / 0.021);
            if (abs(row - 0.5) < 0.16 && abs(h.x) < 0.010 + 0.016 * Hash1(floor((h.y + 0.054) / 0.021) + 2.0)) s.emit = float3(0.10, 0.75, 1.05);
        }
    }
    else if (id == M_SCREEN)
    {
        // A map at night with the road ahead in the company's cyan.
        float3 q = ScreenSpace(c);
        float2 m = q.xy;
        s.albedo = 0.006;
        s.rough = 0.12;
        float3 map = float3(0.012, 0.034, 0.070);
        float land = Noise2(m * 26.0 + 3.0);
        map *= 0.7 + 0.8 * smoothstep(0.45, 0.55, land);
        float2 st = Rot(m, 0.45);
        float grid = min(abs(frac(st.x / 0.034) - 0.5), abs(frac(st.y / 0.041) - 0.5));
        map += float3(0.018, 0.050, 0.085) * smoothstep(0.06, 0.02, grid);
        float way = abs(m.x - 0.030 * sin(m.y * 38.0) + 0.012 - 0.35 * m.y * step(0.0, m.y));
        if (way < 0.0052) map = float3(0.10, 1.25, 1.85);
        float2 me = m - float2(-0.012 + 0.030 * sin(-0.036 * 38.0), -0.036);
        if (length(me) < 0.0105) map = 2.2;
        if (length(me) < 0.0070) map = float3(1.9, 0.72, 0.12);
        if (m.y > 0.052) map = float3(0.020, 0.060, 0.110);
        if (m.y > 0.058 && m.y < 0.066 && m.x > -0.100 && m.x < -0.045) map = float3(0.9, 1.0, 1.1);
        if (m.y > 0.058 && m.y < 0.066 && m.x > 0.055 && m.x < 0.100) map = float3(0.10, 0.75, 1.05);
        s.emit = map;
    }
    else if (id == M_BEAD)
    {
        float3 b = c - BEAD_AT;
        b.xy = Rot(b.xy, 0.10);
        float l = length(b.xy + float2(0.0, 0.0));
        float3 blue = float3(0.010, 0.055, 0.330);
        s.albedo = l < 0.0095 ? 0.008 : l < 0.0185 ? float3(0.070, 0.300, 0.520) : l < 0.0270 ? 0.62 : blue;
        if (b.y > 0.045) s.albedo = frac((b.y - 0.050) / 0.048) < 0.5 ? blue : 0.6;
        s.emit = s.albedo * 0.16;
        s.rough = 0.05;
        s.f0 = 0.07;
    }
    else if (id == M_CORD) { s.albedo = float3(0.020, 0.075, 0.300) * (0.7 + 0.6 * Noise3(c * float3(900.0, 60.0, 900.0))); s.rough = 0.9; }
    else if (id == M_CAPCLOTH)
    {
        float3 q = c - CAP_AT;
        q.xz = Rot(q.xz, 0.75);
        s.albedo = float3(0.40, 0.030, 0.020) * (0.8 + 0.35 * grain);
        float a = atan2(q.x, q.z);
        if (q.y > -0.02 && q.z > -0.10 && abs(frac(a / 1.0472) - 0.5) > 0.488) s.albedo *= 0.45;
        // The company's bands on its front.
        float u = q.x + 0.25 * q.y;
        if (q.z < -0.03 && q.y > 0.012 && q.y < 0.052)
        {
            if (abs(u) < 0.013) s.albedo = 0.62;
            if (abs(u - 0.026) < 0.006) s.albedo = float3(0.03, 0.36, 0.50);
        }

        s.rough = 0.9;
    }

    return true;
}
#endif
