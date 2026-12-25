// The world map's small pictures, drawn alone on nothing (EveningTokens.cs): the truck's two halves and the road events.
// Included twice: first the shapes, then (TOKEN_SURFACES) what they are made of.
#ifndef TOKEN_SURFACES

#define T_CAB 0
#define T_TRAILER 1
#define T_COLD 2

// The map's truck is a little shorter and stouter than the big pictures' one: it is read at the size of a fingertip.
#define TOKEN_CUT 3.4
#define TOKEN_CUT_AT -7.0
#define TOKEN_STOUT 1.16

float3 TokenSpace(float3 t)
{
    if (_Token > T_COLD)
        return t;
    t.xy /= TOKEN_STOUT;
    if (t.z < TOKEN_CUT_AT)
        t.z -= TOKEN_CUT;
    return t;
}

// The road events' small scenes. One thing each, read at the size of a fingertip, all from the same toy box.
#define T_WORKS 10
#define T_ACCIDENT 11
#define T_SNOW 12
#define T_CLOSED 13
#define T_CLEAR 14
#define T_FOG 15
#define T_STORM 16
#define T_FLOCK 17
#define T_TRAFFIC 18
#define T_CONVOY 19

#define C_YELLOW 100
#define C_ORANGE 101
#define C_WHITE 102
#define C_RED 103
#define C_DARK 104
#define C_GLASS 105
#define C_SNOW 106
#define C_WOOL 107
#define C_FACE 108
#define C_GO 109
#define C_BOLT 110
#define C_CLOUD 111
#define C_STORM 112
#define C_PINE 113
#define C_BARK 114
#define C_BRAKE 115
#define C_BLUE 116
#define C_CREAM 117
#define C_PINK 118
#define C_LAMP 119
#define C_GREY 120
#define C_STRIPE 121
#define C_CYAN 122
#define C_SLATE 123

float Ball(float3 p, float3 r)
{
    float k = length(p / r);
    return k < 1e-3 ? -min(r.x, min(r.y, r.z)) : k * (k - 1.0) / length(p / (r * r));
}

float3 Turned(float3 p, float3 at, float yaw)
{
    p -= at;
    p.xz = Rot(p.xz, yaw);
    return p;
}

// A toy car: +z ahead, wheels on y = 0, about 4 m long.
float2 Car(float3 p, int paint)
{
    float3 q = float3(abs(p.x), p.y, p.z);
    float low = Box(p - float3(0, 0.72, 0), float3(0.98, 0.36, 2.05), 0.28);
    low = Smax(low, -CylinderX(float3(p.x, p.y - 0.42, abs(p.z) - 1.28), 0.50, 3.0, 0.03), 0.05);
    float top = Box(p - float3(0, 1.32, -0.18), float3(0.80, 0.40, 1.12), 0.30);
    top = Smax(top, dot(float2(p.y - 1.45, abs(p.z + 0.18) - 0.98), normalize(float2(0.55, 1.0))), 0.08);
    float body = Smin(low, top, 0.10);
    float2 r = float2(body, paint);
    // Windows: a dark band round the cabin, a hair proud of it.
    float band = max(top - 0.018, abs(p.y - 1.40) - 0.165);
    float pillar = min(abs(p.z + 0.18) - 0.05, 9.0);
    band = max(band, -max(pillar, 0.62 - q.x));
    r = Nearer(r, float2(band, C_GLASS));
    float wheel = CylinderX(float3(q.x - 0.86, p.y - 0.42, abs(p.z) - 1.28), 0.42, 0.15, 0.06);
    r = Nearer(r, float2(wheel, C_DARK));
    r = Nearer(r, float2(CylinderX(float3(q.x - 0.98, p.y - 0.42, abs(p.z) - 1.28), 0.22, 0.05, 0.02), C_GREY));
    r = Nearer(r, float2(Box(q - float3(0.66, 0.84, 2.02), float3(0.17, 0.09, 0.05), 0.04), C_LAMP));
    r = Nearer(r, float2(Box(q - float3(0.68, 0.88, -2.03), float3(0.19, 0.10, 0.05), 0.04), C_BRAKE));
    return r;
}

float2 Cone(float3 p)
{
    float l = length(p.xz);
    float d = max(dot(float2(l - 0.40, p.y), normalize(float2(1.0, 0.30))), max(p.y - 1.15, -p.y));
    float2 r = float2(d * 0.95 - 0.02, abs(p.y - 0.62) < 0.15 ? C_WHITE : C_ORANGE);
    return Nearer(r, float2(Box(p - float3(0, 0.05, 0), float3(0.46, 0.05, 0.46), 0.04), C_DARK));
}

// A fir under snow.
float2 Fir(float3 p, float h)
{
    p /= h;
    float l = length(p.xz);
    float2 r = float2(max(l - 0.05, abs(p.y - 0.1) - 0.12), C_BARK);
    [loop] for (int i = 0; i < 3; i++)
    {
        float base = 0.16 + i * 0.24;
        float wide = 0.33 - i * 0.075;
        float y = p.y - base;
        float skirt = max(dot(float2(l - wide * (1.0 + 0.10 * sin(atan2(p.z, p.x) * 7.0 + i)), y), normalize(float2(0.38, wide))), -y);
        r = Nearer(r, float2(skirt * 0.8 - 0.008, y > 0.075 + 0.05 * Noise3(p * 14.0) ? C_SNOW : C_PINE));
    }

    r.x *= h;
    return r;
}

float2 Sheep(float3 p, float size)
{
    p /= size;
    float3 q = float3(abs(p.x), p.y, p.z);
    float wool = Ball(p - float3(0, 0.98, -0.1), float3(0.62, 0.56, 0.92));
    wool = Smin(wool, Ball(p - float3(0, 1.32, 0.62), float3(0.32, 0.30, 0.32)), 0.15);
    wool -= 0.055 * (Cells3(p * 3.4) - 0.5);
    float2 r = float2(wool * 0.8, C_WOOL);
    float3 h = p - float3(0, 1.26, 0.98);
    h.yz = Rot(h.yz, 0.35);
    float head = Ball(h, float3(0.21, 0.23, 0.36));
    head = min(head, Ball(q - float3(0.27, 1.36, 0.80), float3(0.16, 0.06, 0.09)));
    r = Nearer(r, float2(head, C_FACE));
    r = Nearer(r, float2(Capsule(float3(q.x, p.y, abs(p.z + 0.1)), float3(0.30, 0.05, 0.50), float3(0.30, 0.6, 0.48), 0.085), C_FACE));
    r.x *= size;
    return r;
}

float Puffs(float3 p, float seed)
{
    float d = Ball(p, float3(1.9, 0.85, 1.05));
    d = Smin(d, Ball(p - float3(-1.55, -0.12, 0.1), float3(1.15, 0.72, 0.9)), 0.35);
    d = Smin(d, Ball(p - float3(1.65, -0.18, 0.05), float3(1.10, 0.66, 0.85)), 0.35);
    d = Smin(d, Ball(p - float3(-0.55, 0.62, 0.0), float3(1.05, 0.85, 0.85)), 0.30);
    d = Smin(d, Ball(p - float3(0.75, 0.48, 0.05), float3(0.90, 0.72, 0.8)), 0.30);
    return d - 0.05 * Noise3(p * 2.6 + seed);
}

float2 Event(float3 p)
{
    float2 r = float2(1e3, 0);
    if (_Token == T_WORKS)
    {
        float3 e = Turned(p, float3(-0.55, 0, 0.45), -1.95);
        float3 q = float3(abs(e.x), e.y, e.z);
        float track = Box(q - float3(0.86, 0.42, 0), float3(0.26, 0.40, 1.45), 0.34);
        r = float2(track, C_DARK);
        r = Nearer(r, float2(Box(e - float3(0, 0.55, 0), float3(0.66, 0.22, 0.9), 0.08), C_GREY));
        r = Nearer(r, float2(Box(e - float3(0.08, 1.36, -0.42), float3(0.98, 0.46, 1.10), 0.20), C_YELLOW));
        float3 c = e - float3(-0.50, 2.02, 0.32);
        float cab = Box(c, float3(0.46, 0.72, 0.62), 0.16);
        r = Nearer(r, float2(cab, C_YELLOW));
        r = Nearer(r, float2(max(cab - 0.02, max(abs(c.y - 0.12) - 0.38, 0.36 - max(abs(c.x), abs(c.z) - 0.14))), C_GLASS));
        float3 a = float3(e.x - 0.42, e.y, e.z);
        r = Nearer(r, float2(Capsule(a, float3(0, 1.45, 0.5), float3(0, 3.35, 1.75), 0.23), C_YELLOW));
        r = Nearer(r, float2(Capsule(a, float3(0, 3.35, 1.75), float3(0, 1.55, 3.05), 0.18), C_YELLOW));
        float3 b = a - float3(0, 1.05, 2.85);
        float bucket = max(CylinderX(b, 0.62, 0.46, 0.05), -CylinderX(b - float3(0, 0.12, -0.18), 0.50, 0.38, 0.02));
        r = Nearer(r, float2(bucket, C_GREY));
        r = Nearer(r, Cone(p - float3(2.55, 0, -1.7)));
        r = Nearer(r, Cone(p - float3(0.55, 0, -2.35)));
        r = Nearer(r, Cone(p - float3(-1.55, 0, -2.35)));
    }
    else if (_Token == T_ACCIDENT)
    {
        r = Car(Turned(p, float3(-1.55, 0, 0.55), -1.15), C_RED);
        r = Nearer(r, Car(Turned(p, float3(1.75, 0, 0.35), 0.62), C_CREAM));
        // The warning triangle on the road before them.
        float3 t = p - float3(0.15, 0.95, -2.35);
        t.yz = Rot(t.yz, -0.55);
        t.xy /= 1.15;
        float tri = max(-t.y - 0.62, dot(float2(abs(t.x), t.y), float2(0.866, 0.5)) - 0.62);
        r = Nearer(r, float2(max(tri - 0.10, abs(t.z) - 0.07), C_RED));
        r = Nearer(r, float2(max(tri + 0.22, abs(t.z) - 0.10), C_WHITE));
        float mark = min(Box(t - float3(0, 0.02, 0), float3(0.055, 0.22, 0.13), 0.03), Box(t - float3(0, -0.34, 0), float3(0.06, 0.055, 0.13), 0.03));
        r = Nearer(r, float2(mark, C_DARK));
    }
    else if (_Token == T_SNOW || _Token == T_CLOSED)
    {
        float drift = Ball(p - float3(0.2, -0.35, 0.3), float3(3.3, 0.95, 1.9));
        drift = Smin(drift, Ball(p - float3(-1.6, -0.2, -0.7), float3(1.6, 0.8, 1.2)), 0.5);
        r = float2(drift - 0.06 * Noise3(p * 1.8), C_SNOW);
        if (_Token == T_SNOW)
        {
            r = Nearer(r, Fir(p - float3(-0.95, 0.35, 0.55), 4.3));
            r = Nearer(r, Fir(p - float3(1.35, 0.30, 0.10), 3.2));
        }
        else
        {
            float posts = Box(float3(abs(p.x) - 2.55, p.y - 1.0, p.z + 0.5), float3(0.17, 1.05, 0.17), 0.05);
            r = Nearer(r, float2(posts, C_DARK));
            r = Nearer(r, float2(Box(p - float3(0, 1.42, -0.72), float3(3.05, 0.30, 0.09), 0.05), C_STRIPE));
            r = Nearer(r, float2(length(float3(abs(p.x) - 2.55, p.y - 2.22, p.z + 0.5)) - 0.23, C_BRAKE));
            // The no-entry disc over the arm.
            float3 d = p - float3(0, 2.95, -0.35);
            d.yz = Rot(d.yz, -0.55);
            float disc = max(length(d.xy) - 1.12, abs(d.z) - 0.09);
            r = Nearer(r, float2(disc, C_RED));
            r = Nearer(r, float2(max(abs(length(d.xy) - 1.12) - 0.07, abs(d.z) - 0.11), C_WHITE));
            r = Nearer(r, float2(Box(d - float3(0, 0, -0.08), float3(0.72, 0.19, 0.07), 0.04), C_WHITE));
        }
    }
    else if (_Token == T_CLEAR)
    {
        p /= 1.3;
        r = float2(CylinderY(p - float3(0, 0.12, 0), 0.95, 0.12, 0.05), C_WHITE);
        r = Nearer(r, float2(CylinderY(p - float3(0, 1.0, 0), 0.17, 1.0, 0.03), C_GREY));
        float3 b = p - float3(0, 3.20, 0);
        b.yz = Rot(b.yz, -0.55);
        r = Nearer(r, float2(Box(b, float3(0.98, 1.98, 0.42), 0.30), C_SLATE));
        [loop] for (int i = -1; i <= 1; i++)
        {
            float3 l = b - float3(0, i * 1.16, -0.42);
            r = Nearer(r, float2(Ball(l, float3(0.50, 0.50, 0.17)), i < 0 ? C_GO : i == 0 ? C_BARK : C_FACE));
            float hood = max(max(abs(length(l.xy) - 0.60) - 0.045, abs(l.z + 0.18) - 0.26), -l.y - 0.05);
            r = Nearer(r, float2(hood, C_DARK));
        }

        r.x *= 1.3;
    }
    else if (_Token == T_FOG)
    {
        // A car feeling its way out of the fog with its lamps on.
        r = Car(Turned(p, float3(0.35, 0, 0.35), 2.62) / 1.25, C_BLUE);
        r.x *= 1.25;
        float bank = Ball(p - float3(-0.9, 1.55, 2.2), float3(2.9, 1.15, 1.0));
        bank = Smin(bank, Ball(p - float3(1.8, 1.05, 1.9), float3(2.0, 0.95, 1.0)), 0.35);
        bank = Smin(bank, Ball(p - float3(-2.35, 0.55, 0.4), float3(1.5, 0.72, 1.2)), 0.35);
        bank = min(bank, Smin(Ball(p - float3(1.75, 0.30, -1.45), float3(1.95, 0.52, 0.62)), Ball(p - float3(0.3, 0.22, -1.75), float3(1.2, 0.36, 0.50)), 0.30));
        r = Nearer(r, float2(bank - 0.05 * Noise3(p * 2.2), C_CLOUD));
    }
    else if (_Token == T_STORM)
    {
        r = float2(Puffs(p - float3(0, 3.5, 0), 5.0), C_STORM);
        float3 b = p - float3(0.15, 1.4, -0.75);
        float bolt = min(Box(float3(Rot(b.xy - float2(0.12, 0.72), -0.38), b.z), float3(0.24, 0.72, 0.13), 0.03), Box(float3(Rot(b.xy - float2(-0.10, -0.55), -0.38), b.z), float3(0.17, 0.80, 0.13), 0.03));
        bolt = min(bolt, Box(b - float3(0.02, 0.08, 0), float3(0.46, 0.13, 0.13), 0.03));
        r = Nearer(r, float2(bolt, C_BOLT));
        [loop] for (int i = 0; i < 6; i++)
        {
            float x = (i < 3 ? -2.45 + i * 0.72 : 1.05 + (i - 3) * 0.72);
            float y = 1.75 - (i % 2) * 0.85;
            r = Nearer(r, float2(Capsule(p, float3(x, y, -0.6), float3(x - 0.30, y - 0.85, -0.6), 0.10), C_CYAN));
        }
    }
    else if (_Token == T_FLOCK)
    {
        r = Sheep(Turned(p, float3(-1.45, 0, 0.55), -1.9), 1.42);
        r = Nearer(r, Sheep(Turned(p, float3(1.55, 0, 0.75), -1.25), 1.36));
        r = Nearer(r, Sheep(Turned(p, float3(0.35, 0, -1.35), -2.05), 1.40));
        r = Nearer(r, Sheep(Turned(p, float3(-2.25, 0, -1.55), -2.45), 0.92));
    }
    else if (_Token == T_TRAFFIC)
    {
        r = Car(Turned(p, float3(-2.05, 0, 1.55), 0.42), C_BLUE);
        r = Nearer(r, Car(Turned(p, float3(1.25, 0, 1.75), 0.36), C_CREAM));
        r = Nearer(r, Car(Turned(p, float3(0.05, 0, -2.0), 0.40), C_ORANGE));
    }
    else if (_Token == T_CONVOY)
    {
        float3 c = Turned(p, float3(-0.35, 0, -0.35), -2.25);
        r = Car(c / 1.28, C_WHITE);
        r.x *= 1.28;
        c /= 1.28;
        // Ribbons from the bouquet to the mirrors, and the bouquet.
        float3 q = float3(abs(c.x), c.y, c.z);
        r = Nearer(r, float2(Capsule(q, float3(0.0, 1.13, 1.80), float3(0.72, 1.20, 0.80), 0.055), C_PINK));
        float flowers = Ball(c - float3(0, 1.20, 1.55), float3(0.36, 0.22, 0.36)) - 0.09 * (Cells3(c * 4.6) - 0.5);
        r = Nearer(r, float2(flowers * 0.8, Hash3(floor(c * 5.0)) > 0.45 ? C_PINK : C_WHITE));
        // Balloons tied to the boot.
        float3 g = c - float3(0, 1.0, -1.9);
        r = Nearer(r, float2(Ball(g - float3(-0.55, 2.0, -0.2), float3(0.52, 0.62, 0.52)), C_PINK));
        r = Nearer(r, float2(Ball(g - float3(0.55, 2.35, -0.35), float3(0.52, 0.62, 0.52)), C_CYAN));
        r = Nearer(r, float2(Ball(g - float3(0.05, 2.95, -0.1), float3(0.50, 0.60, 0.50)), C_CREAM));
        float strings = min(Capsule(g, float3(0, 0, 0), float3(-0.55, 1.45, -0.2), 0.022), min(Capsule(g, float3(0, 0, 0), float3(0.55, 1.8, -0.35), 0.022), Capsule(g, float3(0, 0, 0), float3(0.05, 2.4, -0.1), 0.022)));
        r = Nearer(r, float2(strings, C_WHITE));
    }

    return r;
}

float2 TokenAt(float3 p)
{
    float3 t = p - _TruckAt.xyz;
    t.xz = Rot(t.xz, _TruckAt.w);
    if (_Token > T_COLD)
    {
        float2 e = Event(t);
        e.x *= 0.8;
        return e;
    }

    _half = _Token == T_CAB ? 1 : 2;
    float2 r = Truck(TokenSpace(t));
    r.x *= 0.85;
    return r;
}

#else

bool TokenSurface(float3 p, float3 t, float3 tn, int id, inout Surface s)
{
    if (id >= 100)
    {
        float grain = 0.88 + 0.22 * Noise3(t * 2.6);
        s.rough = 0.45;
        if (id == C_YELLOW) s.albedo = float3(0.86, 0.46, 0.03);
        else if (id == C_ORANGE) s.albedo = float3(0.90, 0.21, 0.03);
        else if (id == C_WHITE) s.albedo = 0.88;
        else if (id == C_RED) s.albedo = float3(0.70, 0.035, 0.030);
        else if (id == C_DARK) { s.albedo = float3(0.030, 0.034, 0.042); s.rough = 0.6; }
        else if (id == C_GLASS) { s.albedo = float3(0.018, 0.030, 0.045); s.f0 = 0.07; s.rough = 0.04; }
        else if (id == C_SNOW) { s.albedo = float3(0.86, 0.92, 0.98); s.rough = 0.9; s.leaf = 0.3; }
        else if (id == C_WOOL) { s.albedo = float3(0.88, 0.83, 0.74); s.rough = 1.0; s.leaf = 0.35; }
        else if (id == C_FACE) { s.albedo = float3(0.060, 0.045, 0.045); s.rough = 0.7; }
        else if (id == C_GO) { s.albedo = float3(0.05, 0.50, 0.35); s.emit = float3(0.25, 2.6, 1.55); }
        else if (id == C_BOLT) { s.albedo = float3(0.9, 0.8, 0.4); s.emit = float3(2.3, 1.75, 0.62); }
        else if (id == C_CLOUD) { s.albedo = float3(0.50, 0.59, 0.70); s.rough = 1.0; s.leaf = 0.5; }
        else if (id == C_STORM) { s.albedo = lerp(float3(0.150, 0.190, 0.290), float3(0.36, 0.42, 0.55), smoothstep(3.3, 5.0, t.y)); s.rough = 1.0; s.leaf = 0.3; }
        else if (id == C_PINE) { s.albedo = float3(0.040, 0.150, 0.105); s.rough = 0.9; }
        else if (id == C_BARK) { s.albedo = float3(0.120, 0.080, 0.055); s.rough = 0.9; }
        else if (id == C_BRAKE) { s.albedo = float3(0.6, 0.03, 0.02); s.emit = float3(2.2, 0.09, 0.05); }
        else if (id == C_BLUE) s.albedo = float3(0.035, 0.24, 0.50);
        else if (id == C_CREAM) s.albedo = float3(0.82, 0.70, 0.50);
        else if (id == C_PINK) s.albedo = float3(0.86, 0.13, 0.25);
        else if (id == C_LAMP) { s.albedo = 0.8; s.emit = float3(1.2, 1.0, 0.7); }
        else if (id == C_SLATE) { s.albedo = float3(0.115, 0.165, 0.225); s.rough = 0.4; }
        else if (id == C_GREY) { s.albedo = float3(0.30, 0.33, 0.38); s.rough = 0.5; }
        else if (id == C_CYAN) { s.albedo = float3(0.08, 0.52, 0.72); if (_Token == T_STORM) s.emit = float3(0.22, 0.75, 0.95); }
        else if (id == C_STRIPE) s.albedo = frac((t.x + t.y * 0.9) / 1.55) > 0.5 ? float3(0.74, 0.04, 0.035) : 0.88;
        if (id == C_WHITE || id == C_RED || id == C_BLUE || id == C_CREAM || id == C_ORANGE || id == C_YELLOW) s.rough = 0.22;
        s.albedo *= grain;
        return true;
    }

    if (id == M_CHROME && t.y > 3.8 && tn.y > 0.5)
    {
        // The trailer's roof: the biggest thing seen from above, so it carries the trailer's colour.
        s.albedo = _Token == T_COLD && abs(t.x) > 0.42 ? float3(0.24, 0.60, 0.82) : float3(0.90, 0.91, 0.93);
        s.albedo *= 0.94 + 0.08 * Noise3(t * 3.0);
        s.f0 = 0.04;
        s.rough = 0.5;
        return true;
    }

    if (id == M_WALL && _Token == T_COLD)
    {
        // The cold box: ice blue, with a white band round it.
        s.albedo = float3(0.20, 0.52, 0.74) * Stroke(t, float3(1.0, 0.35, 3.0));
        if (abs(tn.x) > 0.5 && abs(t.y - 2.75) < 0.30)
            s.albedo = 0.72;
        if (tn.y > 0.5 && abs(t.x) < 0.36)
            s.albedo = 0.80;
        s.rough = 0.38;
        return true;
    }

    if (id == M_PAINT && abs(tn.z) < 0.9)
    {
        // The red reads as red at a fingertip's size; glass stays the big truck's.
        float side = Rect(float2(t.z + 0.93, t.y - 2.42), float2(0.50, 0.36), 0.10);
        if (abs(tn.x) > 0.55 && t.z < -0.2 && t.z > -1.7 && side < 0.0)
            return false;
        float slope = t.z + max(t.y - 1.98, 0.0) * tan(0.20);
        if (tn.z > 0.35 && slope > -0.2 && Rect(float2(t.x, t.y - 2.47), float2(1.07, 0.42), 0.12) < 0.0)
            return false;
        s.albedo = float3(0.66, 0.050, 0.030) * Stroke(t, float3(0.9, 1.6, 0.9));
        s.rough = 0.16;
        return true;
    }

    if (id == M_WALL)
    {
        s.albedo = float3(0.84, 0.85, 0.87) * Stroke(t, float3(1.0, 0.35, 3.0));
        s.rough = 0.38;
        if (abs(tn.x) > 0.5 && abs(t.y - 1.75) < 0.22)
            s.albedo = float3(0.020, 0.27, 0.42);
        return true;
    }

    return false;
}
#endif
