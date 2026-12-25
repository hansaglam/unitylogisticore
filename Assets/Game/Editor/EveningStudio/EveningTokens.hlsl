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
    if (_Token > T_COLD && (_Token < 37 || _Token > 39) && _Token != 57)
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
#define C_LAMPA 140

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

// The daily rewards: money that grows day by day, from one bundle to a full container; then the daily quests' pictures.
#define T_DAY1 30
#define T_DAY7 36
#define T_GO 37
#define T_LONG 38
#define T_FLEET 39
#define T_STAFF 40
#define T_REROUTE 41
#define T_AVOID 42
#define T_FACILITY 43
#define T_CUP 44
#define T_PODIUM 45
#define T_DRIVER 46

// The badges (ACHIEVEMENT_CONTRACT): what the company did, each standing on one of three plates.
#define T_PARCEL 50
#define T_TOWN 51
#define T_FLAKE 52
#define T_STACK 53
#define T_DOCK 54
#define T_CHART 55
#define T_MONTH 56
#define T_STATUE 57
#define T_ROSE 58
#define T_PLATE 59

#define C_ICE 150
#define C_CHART 151
#define C_ENAMEL 152
#define C_RIM 153

#define C_KRAFT 130
#define C_NOTE 131
#define C_NOTE2 132
#define C_BAND 133
#define C_NAVY 134
#define C_GOLD 135
#define C_GLOW 136
#define C_PLANK 137
#define C_ROAD 138
#define C_LINING 139
#define C_SILVER 141

// A five-pointed star with soft tips, looking towards -z.
float Star(float2 p, float r)
{
    const float2 k1 = float2(0.809016994, -0.587785252);
    const float2 k2 = float2(-k1.x, k1.y);
    p.x = abs(p.x);
    p -= 2.0 * max(dot(k1, p), 0.0) * k1;
    p -= 2.0 * max(dot(k2, p), 0.0) * k2;
    p.x = abs(p.x);
    p.y -= r;
    float2 ba = 0.48 * float2(-k1.y, k1.x) - float2(0, 1);
    float h = clamp(dot(p, ba) / dot(ba, ba), 0.0, r);
    return length(p - ba * h) * sign(p.y * ba.x - p.x * ba.y) - 0.04;
}

// A bundle of notes lying flat: 1.6 long, 0.3 high.
float2 Bundle(float3 p)
{
    float3 q = p - float3(0, 0.15, 0);
    float2 r = float2(Box(q, float3(0.80, 0.150, 0.37), 0.03), C_NOTE);
    r = Nearer(r, float2(Box(q, float3(0.71, 0.157, 0.285), 0.01), C_NOTE2));
    r = Nearer(r, float2(CylinderY(float3(abs(q.x) - 0.44, q.y, q.z), 0.15, 0.164, 0.01), C_NOTE));
    return Nearer(r, float2(Box(q, float3(0.165, 0.166, 0.386), 0.02), C_BAND));
}

float2 OpenCarton(float3 p, float3 h, float open)
{
    float3 q = p - float3(0, h.y, 0);
    float shell = max(Box(q, h, 0.03), -Box(q - float3(0, 0.5, 0), h + float3(-0.07, 0.42, -0.07), 0.01));
    float3 f = p - float3(0, h.y * 2.0 - 0.02, 0);
    float3 a = float3(f.x, f.y, abs(f.z) - h.z + 0.02);
    a.yz = Rot(a.yz, -open);
    shell = min(shell, Box(a - float3(0, h.z * 0.42, 0), float3(h.x * 0.97, h.z * 0.42, 0.028), 0.01));
    float3 b = float3(abs(f.x) - h.x + 0.02, f.y, f.z);
    b.yx = Rot(b.yx, -open * 1.05);
    shell = min(shell, Box(b - float3(0, h.z * 0.40, 0), float3(0.028, h.z * 0.40, h.z * 0.95), 0.01));
    float2 r = float2(shell, C_KRAFT);
    r = Nearer(r, float2(Box(q - float3(h.x * 0.40, -h.y * 0.10, -h.z), float3(h.x * 0.36, h.y * 0.34, 0.015), 0.01), C_WHITE));
    return Nearer(r, float2(Box(q - float3(h.x * 0.40, h.y * 0.10, -h.z), float3(h.x * 0.36, h.y * 0.10, 0.026), 0.01), C_CYAN));
}

float2 GoldBar(float3 p)
{
    float3 q = p - float3(0, 0.21, 0);
    float d = max(abs(q.y) - 0.21, max(dot(float2(abs(q.z) - 0.30, q.y), normalize(float2(1.0, 0.36))), dot(float2(abs(q.x) - 0.72, q.y), normalize(float2(1.0, 0.36)))));
    return float2(d - 0.03, C_GOLD);
}

float2 Carton(float3 p, float3 h)
{
    float3 q = p - float3(0, h.y, 0);
    float2 r = float2(Box(q, h, 0.05), C_KRAFT);
    return Nearer(r, float2(Box(q, float3(0.15, h.y + 0.008, h.z + 0.008), 0.03), C_CREAM));
}

// A house with lit windows on every side.
float2 House(float3 p, float3 h, int wall)
{
    float3 q = p - float3(0, h.y, 0);
    float2 r = float2(Box(q, h, 0.04), wall);
    r = Nearer(r, float2(Box(q - float3(0, h.y, 0), float3(h.x + 0.05, 0.05, h.z + 0.05), 0.02), C_GREY));
    const float cell = 0.44;
    float2 g = (frac(float2(q.x, q.y + h.y) / cell + 0.5) - 0.5) * cell;
    float a = max(Box(float3(g, abs(q.z) - h.z), float3(0.11, 0.14, 0.02), 0.01), max(abs(q.x) - h.x + 0.12, abs(q.y - 0.02) - h.y + 0.16));
    g = (frac(float2(q.z, q.y + h.y) / cell + 0.5) - 0.5) * cell;
    float c = max(Box(float3(g, abs(q.x) - h.x), float3(0.11, 0.14, 0.02), 0.01), max(abs(q.z) - h.z + 0.12, abs(q.y - 0.02) - h.y + 0.16));
    return Nearer(r, float2(min(a, c) * 0.8, C_LAMP));
}

// The road's pin: its tip on the ground, its hole towards the camera.
float2 Pin(float3 p, float size, int paint)
{
    float3 g = p / size - float3(0, 2.6, 0);
    float drop = length(g) - 1.0;
    drop = Smin(drop, max(dot(float2(length(g.xz), -(g.y + 2.6)), normalize(float2(1.0, 0.36))), g.y + 0.36), 0.15);
    float2 r = float2(drop * 0.8, paint);
    float3 n = normalize(float3(0.10, 0.34, -0.94));
    float a = dot(g, n);
    r = Nearer(r, float2(max(length(g - a * n) - 0.46, abs(a - 0.90) - 0.16), C_WHITE));
    r.x *= size;
    return r;
}

// One figure of a counter, 1 high and 0.62 wide, looking towards -z.
float Figure(float2 p, int bars)
{
    const float w = 0.075;
    float d = 1e3;
    if (bars & 1) d = min(d, Rect(p - float2(0, 0.44), float2(0.24, w), 0.05));
    if (bars & 2) d = min(d, Rect(p - float2(0.24, 0.22), float2(w, 0.26), 0.05));
    if (bars & 4) d = min(d, Rect(p - float2(0.24, -0.22), float2(w, 0.26), 0.05));
    if (bars & 8) d = min(d, Rect(p - float2(0, -0.44), float2(0.24, w), 0.05));
    if (bars & 16) d = min(d, Rect(p - float2(-0.24, -0.22), float2(w, 0.26), 0.05));
    if (bars & 32) d = min(d, Rect(p - float2(-0.24, 0.22), float2(w, 0.26), 0.05));
    if (bars & 64) d = min(d, Rect(p, float2(0.24, w), 0.05));
    return d;
}

// A compass rose's points: long and thin, with a ridge down the middle of each.
float Points(float3 p, float reach, float wide)
{
    float2 q = abs(p.xy);
    if (q.x > q.y)
        q = q.yx;
    float side = dot(q - float2(0, reach), normalize(float2(reach - wide, wide)));
    float ridge = dot(float2(q.x, abs(p.z) - 0.30 * saturate(1.0 - q.y / reach) - 0.03), normalize(float2(0.9, 1.0)));
    return max(side, ridge) * 0.7;
}

float2 Badge(float3 p)
{
    float2 r = float2(1e3, 0);
    if (_Token == T_PARCEL)
    {
        // The first load: a carton with its label and our star.
        const float3 h = float3(1.15, 0.80, 0.90);
        r = Carton(p, h);
        float3 q = p - float3(0, h.y, 0);
        r = Nearer(r, float2(Box(q - float3(0.62, -0.08, -h.z), float3(0.36, 0.42, 0.016), 0.01), C_WHITE));
        r = Nearer(r, float2(Box(q - float3(0.62, -0.32, -h.z), float3(0.26, 0.05, 0.028), 0.01), C_SLATE));
        r = Nearer(r, float2(max(Star(float2(q.x - 0.62, q.y - 0.10), 0.22), abs(q.z + h.z) - 0.04) * 0.7, C_CYAN));
    }
    else if (_Token == T_TOWN)
    {
        // A new city: its houses, and the pin that has just been put into it.
        r = float2(CylinderY(p - float3(0, -0.12, 0), 2.45, 0.12, 0.05), C_ROAD);
        r = Nearer(r, House(p - float3(-1.25, 0, 0.75), float3(0.55, 0.95, 0.52), C_CREAM));
        r = Nearer(r, House(p - float3(1.30, 0, 0.62), float3(0.52, 1.25, 0.52), C_BLUE));
        r = Nearer(r, House(p - float3(-1.42, 0, -0.72), float3(0.44, 0.52, 0.42), C_WHITE));
        r = Nearer(r, House(p - float3(1.38, 0, -0.78), float3(0.48, 0.66, 0.42), C_ORANGE));
        r = Nearer(r, House(p - float3(0.02, 0, 1.45), float3(0.46, 1.55, 0.44), C_SLATE));
        r = Nearer(r, Pin(p - float3(0, 0, -0.55), 0.98, C_CYAN));
    }
    else if (_Token == T_FLAKE)
    {
        // Cold: one large crystal.
        float a = atan2(p.x, p.y);
        const float part = 1.04719755;
        a -= part * round(a / part);
        float l = length(p.xy);
        float3 q = float3(abs(sin(a)) * l, cos(a) * l, p.z);
        float d = Box(q - float3(0, 1.0, 0), float3(0.115, 1.02, 0.17), 0.05);
        float3 b = q - float3(0, 0.98, 0);
        b.xy = Rot(b.xy, 0.86);
        d = min(d, Box(b - float3(0, 0.36, 0), float3(0.095, 0.40, 0.15), 0.05));
        b = q - float3(0, 1.48, 0);
        b.xy = Rot(b.xy, 0.86);
        d = min(d, Box(b - float3(0, 0.24, 0), float3(0.085, 0.27, 0.14), 0.05));
        d = min(d, max(q.y - 0.52, abs(p.z) - 0.21) - 0.03);
        r = float2(d * 0.9, C_ICE);
        r = Nearer(r, float2(max(q.y - 0.27, abs(p.z) - 0.29) * 0.9, C_WHITE));
    }
    else if (_Token == T_STACK)
    {
        // A pallet of cartons, strapped.
        float3 g = p - float3(0, 0.46, 0);
        float3 at = float3(g.x > 0 ? 0.80 : -0.80, clamp(floor(g.y / 0.86), 0.0, 1.0), g.z > 0 ? 0.68 : -0.68);
        r = Carton(g - float3(at.x, at.y * 0.86, at.z), float3(0.77, 0.42, 0.65));
        r = Nearer(r, Carton(g - float3(-0.55, 1.72, 0.25), float3(0.74, 0.42, 0.62)));
        r.x *= 0.9;
        float3 q = p - float3(0, 1.32, 0);
        float strap = max(Box(q, float3(1.60, 0.88, 1.36), 0.04), min(abs(abs(p.x) - 1.18) - 0.07, abs(p.y - 1.32) - 0.06));
        r = Nearer(r, float2(strap, C_CYAN));
        r = Nearer(r, float2(Box(g - float3(-0.80, 0.44, -1.33), float3(0.24, 0.17, 0.02), 0.01), C_WHITE));
        r = Nearer(r, float2(Box(g - float3(0.80, 1.30, -1.33), float3(0.24, 0.17, 0.02), 0.01), C_WHITE));
        float deck = Box(float3(p.x, p.y - 0.38, frac(p.z / 0.56 + 0.5) * 0.56 - 0.28), float3(1.80, 0.06, 0.21), 0.02);
        deck = max(deck, abs(p.z) - 1.38);
        float runner = Box(float3(abs(abs(p.x) - 0.80) - 0.80, p.y - 0.18, p.z), float3(0.17, 0.16, 1.36), 0.03);
        r = Nearer(r, float2(min(deck, runner), C_PLANK));
    }
    else if (_Token == T_DOCK)
    {
        // The fifth ramp: a dock's door half up, the hall lit behind it.
        float3 q = p - float3(0, 1.95, 0);
        float wall = max(Box(q, float3(2.15, 1.95, 0.42), 0.05), -Box(q - float3(0, -0.45, -0.3), float3(1.28, 1.22, 0.62), 0.03));
        r = float2(wall, C_SLATE);
        r = Nearer(r, float2(Box(q - float3(0, -0.45, 0.36), float3(1.32, 1.26, 0.04), 0.01), C_GLOW));
        float frame = max(Box(q - float3(0, -0.40, -0.48), float3(1.52, 1.42, 0.12), 0.06), -Box(q - float3(0, -0.52, -0.5), float3(1.24, 1.26, 0.4), 0.03));
        r = Nearer(r, float2(frame, C_DARK));
        float slat = 0.02 * smoothstep(-0.5, 0.5, sin(q.y * 19.0));
        r = Nearer(r, float2(Box(q - float3(0, 0.30, -0.36), float3(1.26, 0.46, 0.04 + slat), 0.01) * 0.8, C_WHITE));
        r = Nearer(r, float2(Box(q - float3(0, 1.30, -0.62), float3(1.90, 0.07, 0.40), 0.03), C_CYAN));
        r = Nearer(r, float2(Box(float3(abs(q.x) - 1.42, q.y + 1.62, q.z + 0.56), float3(0.14, 0.24, 0.12), 0.05), C_YELLOW));
        r = Nearer(r, Carton(p - float3(-0.45, 0.02, -0.08), float3(0.52, 0.42, 0.36)));
        r = Nearer(r, float2(Box(p - float3(0, -0.08, -0.55), float3(2.30, 0.09, 1.15), 0.04), C_ROAD));
        r = Nearer(r, float2(Box(q - float3(0, 1.62, -0.45), float3(0.44, 0.36, 0.05), 0.04), C_NAVY));
        r = Nearer(r, float2(max(Figure((q.xy - float2(0, 1.62)) / 0.60, 109) * 0.60, abs(q.z + 0.51) - 0.03) * 0.8, C_LAMP));
    }
    else if (_Token == T_CHART)
    {
        // A whole region: the road map unfolded, a pin in every part of it.
        float fold = abs(frac(p.x / 2.2 + 0.25) - 0.5) * 2.0 - 0.5;
        float3 q = float3(p.x, p.y - 1.55, p.z - fold * 0.40);
        r = float2(Box(q, float3(2.20, 1.50, 0.035), 0.01) * 0.75, C_CHART);
        r = Nearer(r, Pin(p - float3(-1.30, 1.30, -0.36), 0.44, C_RED));
        r = Nearer(r, Pin(p - float3(0.12, 0.72, -0.36), 0.44, C_CYAN));
        r = Nearer(r, Pin(p - float3(1.35, 1.62, -0.36), 0.44, C_YELLOW));
    }
    else if (_Token == T_MONTH)
    {
        // Thirty days: a tear-off calendar.
        float3 q = p - float3(0, 1.65, 0);
        q.yz = Rot(q.yz, -0.10);
        r = float2(Box(q - float3(0, 0, 0.10), float3(1.62, 1.55, 0.10), 0.08), C_NAVY);
        r = Nearer(r, float2(Box(q - float3(0, -0.10, -0.06), float3(1.50, 1.38, 0.08), 0.04), C_WHITE));
        r = Nearer(r, float2(Box(q - float3(0, 1.14, -0.08), float3(1.62, 0.40, 0.13), 0.06), C_RED));
        float3 g = float3(abs(q.x) - 0.85, q.y - 1.52, q.z + 0.02);
        r = Nearer(r, float2(length(float2(length(g.yz) - 0.24, g.x)) - 0.065, C_SILVER));
        float2 f = q.xy - float2(0, -0.38);
        float n = min(Figure((f + float2(0.52, 0)) / 1.40, 79), Figure((f - float2(0.52, 0)) / 1.40, 63)) * 1.40;
        r = Nearer(r, float2(max(n, abs(q.z + 0.15) - 0.05) * 0.8, C_NAVY));
    }
    else if (_Token == T_ROSE)
    {
        // Everywhere: a gold compass rose.
        r = float2(Points(p, 2.30, 0.42), C_GOLD);
        float3 q = p;
        q.xy = Rot(q.xy, 0.78539816);
        r = Nearer(r, float2(Points(q, 1.55, 0.36), C_SILVER));
        float l = length(p.xy);
        r = Nearer(r, float2(length(float2(l - 1.32, p.z)) - 0.075, C_GOLD));
        r = Nearer(r, float2(length(p - float3(0, 0, -0.30)) - 0.20, C_CYAN));
    }
    else if (_Token >= T_PLATE)
    {
        // The plate: enamel in a metal rim of twelve soft waves, looking towards -z.
        float l = length(p.xy);
        float a = atan2(p.x, p.y);
        float wave = 2.0 + 0.075 * cos(a * 12.0);
        float2 rim = float2(l - wave, abs(p.z) - 0.20);
        float body = length(max(rim, 0.0)) + min(max(rim.x, rim.y), 0.0) - 0.05;
        body = max(body, -max(l - 1.72, abs(p.z + 0.26) - 0.14));
        r = float2(body * 0.8, C_RIM);
        r = Nearer(r, float2(length(float2(l - 1.71, p.z + 0.17)) - 0.045, C_RIM));
        r = Nearer(r, float2(max(l - 1.70, abs(p.z) - 0.135), C_ENAMEL));
    }

    return r;
}

float2 Prize(float3 p)
{
    if (_Token >= T_PARCEL)
        return Badge(p);

    float2 r = float2(1e3, 0);
    if (_Token == T_DAY1)
    {
        r = Bundle(p);
    }
    else if (_Token == T_DAY1 + 1)
    {
        r = Bundle(Turned(p, float3(-0.10, 0, -0.42), 0.05));
        r = Nearer(r, Bundle(Turned(p, float3(0.12, 0, 0.42), -0.06)));
        r = Nearer(r, Bundle(Turned(p, float3(0.02, 0.32, -0.02), 0.42)));
    }
    else if (_Token == T_DAY1 + 2)
    {
        r = OpenCarton(p, float3(1.05, 0.62, 0.80), 2.15);
        float3 b = Turned(p, float3(-0.22, 0.92, 0.10), 0.20);
        b.xy = Rot(b.xy, 0.42);
        r = Nearer(r, Bundle(b));
        b = Turned(p, float3(0.30, 0.96, -0.20), -0.22);
        b.xy = Rot(b.xy, -0.52);
        r = Nearer(r, Bundle(b));
    }
    else if (_Token == T_DAY1 + 3)
    {
        r = OpenCarton(p - float3(-0.45, 0, 0.25), float3(1.25, 0.80, 0.90), 2.05);
        [loop] for (int i = 0; i < 4; i++)
        {
            float3 b = Turned(p, float3(-0.95 + (i % 2) * 0.95, 1.20 + (i / 2) * 0.26, 0.55 - (i % 3) * 0.32), 0.5 - i * 0.42);
            b.xy = Rot(b.xy, i % 2 == 0 ? 0.34 : -0.30);
            r = Nearer(r, Bundle(b));
        }

        r = Nearer(r, Bundle(Turned(p, float3(1.35, 0, -0.95), 0.25)));
        r = Nearer(r, Bundle(Turned(p, float3(1.42, 0.32, -0.92), -0.10)));
        r = Nearer(r, Bundle(Turned(p, float3(-0.55, 0, -1.35), -0.12)));
    }
    else if (_Token == T_DAY1 + 4)
    {
        // An open flight case, packed.
        float3 h = float3(1.95, 0.42, 1.30);
        float3 q = p - float3(0, h.y, 0);
        float tray = max(Box(q, h, 0.10), -Box(q - float3(0, 0.5, 0), h + float3(-0.13, 0.30, -0.13), 0.05));
        r = float2(tray, C_NAVY);
        r = Nearer(r, float2(max(Box(q, h + 0.03, 0.10), max(h.y - 0.09 - q.y, -Box(q, h - float3(0.10, -1.0, 0.10), 0.05))), C_GREY));
        float3 lid = p - float3(0, h.y * 2.0, h.z);
        lid.yz = Rot(lid.yz, -0.30);
        float3 l = lid - float3(0, h.z, 0.16);
        float cover = max(Box(l, float3(h.x, h.z, 0.17), 0.10), -Box(l - float3(0, 0, -0.22), float3(h.x - 0.13, h.z - 0.13, 0.22), 0.05));
        r = Nearer(r, float2(cover, C_NAVY));
        r = Nearer(r, float2(Box(l - float3(0, 0, 0.02), float3(h.x - 0.12, h.z - 0.12, 0.03), 0.01), C_LINING));
        float3 e = float3(abs(q.x) - h.x + 0.06, abs(q.y) - h.y + 0.06, abs(q.z) - h.z + 0.06);
        r = Nearer(r, float2(length(e) - 0.17, C_GREY));
        r = Nearer(r, float2(Box(float3(abs(p.x) - 0.95, p.y - 0.74, p.z + h.z + 0.02), float3(0.16, 0.15, 0.06), 0.03), C_GREY));
        r = Nearer(r, float2(Box(p - float3(0, 0.45, -h.z - 0.10), float3(0.42, 0.07, 0.06), 0.05), C_DARK));
        float3 g = float3(abs(p.x) - 0.90, p.y - 0.42, p.z);
        float row = clamp(round(g.z / 0.80), -1.0, 1.0);
        g.z -= row * 0.80;
        r = Nearer(r, Bundle(g));
        g.y -= 0.31;
        r = Nearer(r, Bundle(g));
    }
    else if (_Token == T_DAY1 + 5)
    {
        // A whole pallet of it, strapped.
        float3 g = p - float3(0, 0.46, 0);
        float3 cell = float3(clamp(round(g.x / 1.66 - 0.5), -1.0, 0.0) + 0.5, clamp(floor(g.y / 0.32), 0.0, 5.0), clamp(round(g.z / 0.79), -1.0, 1.0));
        r = Bundle(g - float3(cell.x * 1.66, cell.y * 0.32, cell.z * 0.79));
        r.x *= 0.9;
        float3 q = p - float3(0, 1.42, 0);
        float wrap = Box(q, float3(1.68, 0.99, 1.20), 0.04);
        float strap = max(wrap, min(abs(abs(p.x) - 0.82) - 0.09, abs(p.y - 1.42) - 0.07));
        r = Nearer(r, float2(strap, C_CYAN));
        float deck = Box(float3(p.x, p.y - 0.38, frac(p.z / 0.56 + 0.5) * 0.56 - 0.28), float3(1.85, 0.06, 0.21), 0.02);
        deck = max(deck, abs(p.z) - 1.38);
        float runner = Box(float3(abs(abs(p.x) - 0.82) - 0.82, p.y - 0.18, p.z), float3(0.17, 0.16, 1.36), 0.03);
        r = Nearer(r, float2(min(deck, runner), C_PLANK));
    }
    else if (_Token == T_DAY7)
    {
        // The week's prize: a container with its doors open, full, lit from inside, and Gold before it.
        float3 h = float3(1.80, 1.60, 1.90);
        float3 q = p - float3(0, h.y + 0.12, 1.3);
        float rib = 0.05 * smoothstep(-0.4, 0.4, sin(q.z * 9.5));
        float hull = Box(q, h - float3(0.02 + rib, 0.02 + rib * 0.6, 0.0), 0.05);
        hull = max(hull, -Box(q - float3(0, 0, -0.4), h - float3(0.14, 0.14, 0.05), 0.03));
        r = float2(hull * 0.8, C_NAVY);
        float3 e = float3(abs(q.x) - h.x, abs(q.y) - h.y, q.z + h.z);
        float rim = min(Box(float3(e.x, q.y, e.z), float3(0.11, h.y + 0.10, 0.11), 0.03), Box(float3(q.x, e.y, e.z), float3(h.x + 0.10, 0.11, 0.11), 0.03));
        r = Nearer(r, float2(rim, C_CYAN));
        r = Nearer(r, float2(Box(q - float3(0, h.y - 0.20, -0.75), float3(1.45, 0.04, 0.85), 0.01), C_GLOW));
        float3 d = float3(abs(q.x) - h.x, q.y, q.z + h.z);
        d.xz = Rot(d.xz, 0.52);
        float door = Box(d - float3(0.62, 0, 0), float3(0.60, h.y - 0.02, 0.06), 0.03);
        r = Nearer(r, float2(door, C_NAVY));
        r = Nearer(r, float2(min(CylinderY(float3(abs(d.x - 0.62) - 0.27, d.y, d.z + 0.10), 0.045, h.y - 0.12, 0.02), Box(float3(d.x - 0.62, d.y, d.z + 0.10), float3(0.32, 0.05, 0.05), 0.02)), C_GREY));
        // Three tiers of money, each a row lower than the one behind it.
        [loop] for (int i = 0; i < 3; i++)
        {
            float3 g = p - float3(0, 0.26, -0.10 + i * 0.79);
            float2 cell = float2(clamp(round(g.x / 1.62 - 0.5), -1.0, 0.0) + 0.5, clamp(floor(g.y / 0.32), 0.0, 3.0 + i));
            float2 money = Bundle(g - float3(cell.x * 1.62, cell.y * 0.32, 0));
            money.x *= 0.85;
            r = Nearer(r, money);
        }

        float3 b = Turned(p, float3(0.0, 0, -1.75), 0.10) / 1.18;
        float2 gold = GoldBar(b - float3(-0.80, 0, 0));
        gold = Nearer(gold, GoldBar(b - float3(0.82, 0, 0.05)));
        gold = Nearer(gold, GoldBar(b - float3(0.02, 0.45, 0.02)));
        gold.x *= 1.18;
        r = Nearer(r, gold);
    }
    else if (_Token == T_STAFF)
    {
        float3 q = p - float3(0, 0.35, 0);
        float dome = Ball(q, float3(1.18, 1.12, 1.42));
        dome = max(dome, -q.y);
        dome = max(dome, -Ball(q, float3(1.08, 1.0, 1.30)));
        float ridge = max(abs(q.x) - 0.20, max(Ball(q, float3(1.27, 1.22, 1.52)), -q.y));
        float ridges = max(abs(abs(q.x) - 0.52) - 0.06, max(Ball(q, float3(1.23, 1.17, 1.47)), -q.y));
        float2 r2 = float2(Smin(dome, min(ridge, ridges), 0.05), C_YELLOW);
        float3 b = q - float3(0, 0.02, -0.18);
        float brim = max(length(b.xz / float2(1.0, 1.28)) - 1.42, abs(b.y + 0.16 * smoothstep(0.9, 1.9, -b.z)) - 0.06);
        r = Nearer(r2, float2(brim * 0.75, C_YELLOW));
        r = Nearer(r, float2(Box(q - float3(0, 0.46, -1.33), float3(0.34, 0.20, 0.10), 0.06), C_CYAN));
    }
    else if (_Token == T_REROUTE)
    {
        r = float2(CylinderY(p - float3(0, 2.0, 0), 0.13, 2.0, 0.03), C_GREY);
        r = Nearer(r, float2(CylinderY(p - float3(0, 0.10, 0), 0.85, 0.10, 0.05), C_WHITE));
        float3 a = Turned(p, float3(0.25, 3.35, -0.18), 0.18);
        float right_ = max(Box(a, float3(1.75, 0.52, 0.10), 0.03), dot(float2(a.x - 1.75, abs(a.y)), float2(0.78, 0.626)));
        r = Nearer(r, float2(right_, C_CYAN));
        float3 b = Turned(p, float3(-0.25, 2.10, -0.18), -0.22);
        float left_ = max(Box(b, float3(1.70, 0.50, 0.10), 0.03), dot(float2(-b.x - 1.70, abs(b.y)), float2(0.78, 0.626)));
        r = Nearer(r, float2(left_, C_YELLOW));
        float line_ = min(max(Box(a - float3(-0.25, 0, -0.10), float3(0.95, 0.10, 0.03), 0.01), -9.0), Box(b - float3(0.25, 0, -0.10), float3(0.95, 0.10, 0.03), 0.01));
        float ta = max(abs(a.z + 0.10) - 0.03, max(dot(float2(a.x - 1.22, abs(a.y)), float2(0.707, 0.707)), 0.70 - a.x));
        float tb = max(abs(b.z + 0.10) - 0.03, max(dot(float2(-b.x - 1.22, abs(b.y)), float2(0.707, 0.707)), 0.70 + b.x));
        r = Nearer(r, float2(min(min(max(line_, 0.0) + min(line_, 0.0), ta), tb), C_WHITE));
    }
    else if (_Token == T_AVOID)
    {
        float3 q = p - float3(0, 0, 0.5);
        float posts = Box(float3(abs(q.x) - 1.75, q.y - 1.05, q.z), float3(0.13, 1.05, 0.13), 0.04);
        posts = min(posts, Box(float3(abs(q.x) - 1.75, q.y - 0.09, q.z), float3(0.16, 0.09, 0.62), 0.04));
        r = float2(posts, C_DARK);
        r = Nearer(r, float2(Box(q - float3(0, 1.72, -0.18), float3(2.25, 0.32, 0.08), 0.04), C_STRIPE));
        r = Nearer(r, float2(Box(q - float3(0, 0.92, -0.18), float3(2.25, 0.24, 0.08), 0.04), C_STRIPE));
        r = Nearer(r, float2(length(float3(abs(q.x) - 1.75, q.y - 2.30, q.z)) - 0.24, C_LAMPA));
        r = Nearer(r, Cone(p - float3(-1.35, 0, -1.25)));
        r = Nearer(r, Cone(p - float3(0.55, 0, -1.65)));
    }
    else if (_Token == T_FACILITY)
    {
        // A forklift with a carton on its forks: +z ahead.
        float3 q = float3(abs(p.x), p.y, p.z);
        float body = Smin(Box(p - float3(0, 0.95, -1.15), float3(0.82, 0.55, 0.72), 0.22), Box(p - float3(0, 0.66, -0.1), float3(0.80, 0.28, 0.98), 0.14), 0.12);
        r = float2(body, C_YELLOW);
        r = Nearer(r, float2(Box(p - float3(0, 1.62, -0.62), float3(0.42, 0.42, 0.10), 0.08), C_DARK));
        r = Nearer(r, float2(Box(p - float3(0, 1.10, -0.20), float3(0.42, 0.14, 0.42), 0.08), C_DARK));
        float bars = min(Capsule(q, float3(0.72, 1.3, -1.45), float3(0.66, 2.75, -1.10), 0.06), Capsule(q, float3(0.72, 0.9, 0.78), float3(0.66, 2.75, 0.42), 0.06));
        r = Nearer(r, float2(bars, C_DARK));
        r = Nearer(r, float2(Box(p - float3(0, 2.80, -0.34), float3(0.76, 0.05, 0.86), 0.04), C_YELLOW));
        r = Nearer(r, float2(CylinderX(float3(q.x - 0.74, p.y - 0.42, p.z - 0.62), 0.42, 0.17, 0.06), C_DARK));
        r = Nearer(r, float2(CylinderX(float3(q.x - 0.74, p.y - 0.36, p.z + 1.25), 0.36, 0.15, 0.06), C_DARK));
        r = Nearer(r, float2(CylinderX(float3(q.x - 0.90, p.y - 0.42, p.z - 0.62), 0.20, 0.03, 0.02), C_GREY));
        float mast = min(Box(float3(q.x - 0.46, p.y - 1.62, p.z - 1.12), float3(0.08, 1.50, 0.10), 0.02), Box(p - float3(0, 3.02, 1.12), float3(0.50, 0.08, 0.10), 0.02));
        r = Nearer(r, float2(mast, C_GREY));
        r = Nearer(r, float2(Box(float3(q.x - 0.36, p.y - 0.66, p.z - 1.95), float3(0.10, 0.04, 0.80), 0.02), C_GREY));
        float3 c = p - float3(0, 0.72, 2.06);
        r = Nearer(r, float2(Box(c - float3(0, 0.66, 0), float3(0.88, 0.66, 0.78), 0.04), C_KRAFT));
        r = Nearer(r, float2(Box(c - float3(0, 0.66, 0), float3(0.15, 0.672, 0.792), 0.02), C_CREAM));
        r = Nearer(r, float2(Box(c - float3(0.88, 0.62, 0.28), float3(0.012, 0.24, 0.26), 0.01), C_CYAN));
        r = Nearer(r, float2(Box(q - float3(0.52, 1.0, -1.88), float3(0.14, 0.10, 0.04), 0.03), C_BRAKE));
    }
    else if (_Token == T_CUP)
    {
        // The company's score: a silver cup on a navy foot, our cyan star on it.
        r = float2(Box(p - float3(0, 0.26, 0), float3(0.98, 0.26, 0.98), 0.07), C_NAVY);
        r = Nearer(r, float2(Box(p - float3(0, 0.62, 0), float3(0.74, 0.14, 0.74), 0.05), C_NAVY));
        r = Nearer(r, float2(Box(p - float3(0, 0.27, -0.99), float3(0.46, 0.12, 0.02), 0.01), C_CYAN));
        float around = length(p.xz);
        float y = p.y;
        float stem = 0.17 + 0.42 * smoothstep(1.10, 0.74, y) + 0.30 * smoothstep(1.35, 1.75, y);
        float2 r3 = float2(max(around - stem, abs(y - 1.20) - 0.46) * 0.6, C_SILVER);
        float knob = length(float2(around * 0.85, y - 1.32)) - 0.27;
        r3.x = Smin(r3.x, knob, 0.08);
        // The bowl opens upwards; its rim is rolled.
        float k = saturate((y - 1.55) / 1.75);
        float bowl = around - (0.22 + 0.98 * pow(k, 0.42));
        float shell_ = max(abs(bowl) - 0.055, max(1.55 - y, y - 3.28));
        shell_ = min(shell_, max(bowl, max(1.55 - y, y - 1.85)));
        r3.x = Smin(r3.x, shell_ * 0.7, 0.05);
        r3.x = min(r3.x, length(float2(around - 1.20, y - 3.28)) - 0.085);
        // Two handles.
        float3 h = float3(abs(p.x) - 1.14 + 0.44 * smoothstep(2.75, 1.85, y), y - 2.62, p.z);
        float2 e = h.xy / float2(0.62, 0.72);
        float ring = length(float2((length(e) - 1.0) * 0.62, h.z)) - 0.085;
        r3.x = Smin(r3.x, max(ring, -h.x - 0.12) * 0.8, 0.04);
        r = Nearer(r, r3);
        float front = around - 1.16;
        r = Nearer(r, float2(max(Star(p.xy - float2(0, 2.62), 0.52), max(abs(p.z + 1.05) - 0.16, -9.0)) * 0.7, C_CYAN));
    }
    else if (_Token == T_PODIUM)
    {
        // The week's race: three steps, the star over the highest.
        r = float2(Box(p - float3(0, 0.95, 0), float3(0.78, 0.95, 0.78), 0.06), C_CYAN);
        r = Nearer(r, float2(Box(p - float3(-1.60, 0.64, 0), float3(0.78, 0.64, 0.78), 0.06), C_WHITE));
        r = Nearer(r, float2(Box(p - float3(1.60, 0.42, 0), float3(0.78, 0.42, 0.78), 0.06), C_NAVY));
        r = Nearer(r, float2(Box(p - float3(0, 1.93, 0), float3(0.84, 0.05, 0.84), 0.03), C_WHITE));
        r = Nearer(r, float2(Box(p - float3(-1.60, 1.31, 0), float3(0.80, 0.05, 0.84), 0.03), C_GREY));
        r = Nearer(r, float2(Box(p - float3(1.60, 0.87, 0), float3(0.80, 0.05, 0.84), 0.03), C_GREY));
        float3 s = Turned(p, float3(0, 3.10, 0), 0.0);
        s.xz = Rot(s.xz, -0.25);
        r = Nearer(r, float2(max(Star(s.xy, 0.92), abs(s.z) - 0.17) * 0.8, C_SILVER));
    }
    else if (_Token == T_DRIVER)
    {
        // A driver's card on its band.
        float3 q = Turned(p, float3(0, 1.9, 0), 0.10);
        float card = Extrude(Rect(q.xy, float2(1.22, 1.62), 0.22), q.z, 0.08, 0.03);
        card = max(card, -Box(q - float3(0, 1.36, 0), float3(0.34, 0.075, 0.5), 0.06));
        r = float2(card, C_WHITE);
        r = Nearer(r, float2(max(Extrude(Rect(q.xy, float2(1.21, 1.61), 0.21), q.z, 0.10, 0.02), 1.06 - q.y), C_CYAN));
        r.x = max(r.x, -Box(q - float3(0, 1.36, 0), float3(0.34, 0.075, 0.5), 0.06));
        // The face field: a head, shoulders and a cap's peak.
        float field = Extrude(Rect(q.xy - float2(0, 0.18), float2(0.78, 0.74), 0.10), q.z + 0.08, 0.03, 0.01);
        r = Nearer(r, float2(field, C_NAVY));
        float head = max(length((q.xy - float2(0, 0.36)) / float2(0.27, 0.32)) * 0.3 - 0.3, abs(q.z + 0.12) - 0.05);
        float shoulders = max(max(length((q.xy - float2(0, -0.56)) / float2(0.60, 0.52)) * 0.55 - 0.55, -0.55 - q.y), abs(q.z + 0.12) - 0.05);
        r = Nearer(r, float2(head, C_CREAM));
        r = Nearer(r, float2(shoulders, C_RED));
        float cap = max(length((q.xy - float2(0, 0.50)) / float2(0.31, 0.27)) * 0.29 - 0.29, max(abs(q.z + 0.13) - 0.06, 0.50 - q.y));
        cap = min(cap, Box(q - float3(0.05, 0.50, -0.16), float3(0.36, 0.045, 0.09), 0.03));
        r = Nearer(r, float2(cap, C_RED));
        r = Nearer(r, float2(Box(q - float3(0, -0.90, -0.09), float3(0.78, 0.085, 0.02), 0.01), C_SLATE));
        r = Nearer(r, float2(Box(q - float3(-0.24, -1.22, -0.09), float3(0.54, 0.075, 0.02), 0.01), C_GREY));
        // The band through its slot.
        float3 b = q - float3(0, 2.15, 0);
        float band = max(abs(abs(b.x) - 0.10 - 0.28 * saturate((b.y + 0.8) / 1.9)) - 0.115, max(abs(b.z) - 0.03, abs(b.y) - 0.82));
        r = Nearer(r, float2(band * 0.8, C_BLUE));
        r = Nearer(r, float2(Box(q - float3(0, 1.40, 0), float3(0.17, 0.12, 0.13), 0.03), C_SILVER));
    }

    return r;
}

// The quests that show our truck: alone, on a long road to a pin, two of them.
bool TruckToken() { return _Token <= T_COLD || (_Token >= T_GO && _Token <= T_FLEET) || _Token == T_STATUE; }

#define FLEET_ASIDE 4.4
float3 FleetSpace(float3 t)
{
    if (_Token == T_FLEET && t.x + t.z * 0.10 > FLEET_ASIDE * 0.5)
        t -= float3(FLEET_ASIDE, 0, -2.2);
    return t;
}

float2 LongRoad(float3 t)
{
    float3 q = t - float3(0, -0.20, -1.2);
    float2 r = float2(Box(q, float3(2.45, 0.20, 10.8), 0.5), C_ROAD);
    float dash = Box(float3(abs(q.x) - 2.05, q.y - 0.20, q.z), float3(0.09, 0.02, 9.9), 0.01);
    dash = min(dash, Box(float3(q.x, q.y - 0.20, q.z - 8.6), float3(0.12, 0.02, 1.0), 0.01));
    r = Nearer(r, float2(dash, C_WHITE));
    // The pin at the road's end.
    float3 g = t - float3(0, 5.35, 7.0);
    float drop = length(g) - 1.75;
    float point_ = max(dot(float2(length(g.xz), -(g.y + 4.55)), normalize(float2(1.0, 0.36))), g.y + 0.62);
    drop = Smin(drop, point_, 0.25);
    r = Nearer(r, float2(drop * 0.8, C_CYAN));
    // The hole faces the camera: it looks along the token's diagonal.
    float3 n = normalize(float3(0.48, 0.56, -0.67));
    float a = dot(g, n);
    float hole = max(length(g - a * n) - 0.78, abs(a - 1.62) - 0.22);
    return Nearer(r, float2(hole, C_WHITE));
}

float2 TokenAt(float3 p)
{
    float3 t = p - _TruckAt.xyz;
    t.xz = Rot(t.xz, _TruckAt.w);
    if (!TruckToken())
    {
        float2 e = _Token >= T_DAY1 ? Prize(t) : Event(t);
        e.x *= 0.8;
        return e;
    }

    _half = _Token == T_CAB ? 1 : _Token <= T_COLD ? 2 : 0;
    float2 r = Truck(TokenSpace(FleetSpace(t)));
    r.x *= _Token == T_FLEET ? 0.7 : 0.85;
    if (_Token == T_LONG)
        r = Nearer(r, LongRoad(t));
    return r;
}

#else

bool TokenSurface(float3 p, float3 t, float3 tn, int id, inout Surface s)
{
    if (_Token == T_STATUE)
    {
        // The company's own truck in gold.
        s.albedo = float3(0.92, 0.36, 0.018) * (0.90 + 0.16 * Noise3(t * 2.6));
        s.f0 = 0.18;
        s.rough = 0.24;
        s.emit = float3(0.08, 0.030, 0.0);
        return true;
    }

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
        else if (id == C_KRAFT) { s.albedo = float3(0.56, 0.33, 0.155) * (0.86 + 0.24 * Noise3(t * float3(1.5, 9.0, 1.5))); s.rough = 0.85; }
        else if (id == C_NOTE) { s.albedo = float3(0.030, 0.34, 0.33); if (abs(tn.y) < 0.4) s.albedo = lerp(float3(0.16, 0.50, 0.48), float3(0.045, 0.24, 0.24), step(0.5, frac(t.y * 19.0))); s.rough = 0.8; }
        else if (id == C_NOTE2) { s.albedo = float3(0.27, 0.67, 0.60); s.rough = 0.8; }
        else if (id == C_BAND) { s.albedo = float3(0.90, 0.80, 0.62); s.rough = 0.8; }
        else if (id == C_NAVY) { s.albedo = float3(0.030, 0.085, 0.170); s.rough = 0.35; }
        else if (id == C_GOLD) { s.albedo = float3(0.92, 0.36, 0.018); s.f0 = 0.16; s.rough = 0.25; s.emit = float3(0.10, 0.036, 0.0); }
        else if (id == C_SILVER) { s.albedo = float3(0.72, 0.77, 0.84); s.f0 = float3(0.20, 0.22, 0.25); s.rough = 0.20; }
        else if (id == C_GLOW) { s.albedo = 0.9; s.emit = float3(9.0, 5.6, 2.5); }
        else if (id == C_PLANK) { s.albedo = float3(0.50, 0.31, 0.155) * (0.80 + 0.35 * Noise3(t * float3(1.2, 6.0, 8.0))); s.rough = 0.9; }
        else if (id == C_ROAD) { s.albedo = float3(0.075, 0.095, 0.125); s.rough = 0.8; }
        else if (id == C_LINING) { s.albedo = float3(0.10, 0.22, 0.32); s.rough = 0.9; }
        else if (id == C_ICE) { s.albedo = float3(0.36, 0.72, 0.90); s.f0 = 0.10; s.rough = 0.12; s.emit = float3(0.03, 0.11, 0.17); }
        else if (id == C_CHART)
        {
            // Land, sea in one corner, a few roads; the back of the folds stays paper.
            float2 m = t.xy;
            float coast = m.x * 0.55 + m.y - 3.05 + 0.22 * sin(m.x * 3.1) + 0.12 * sin(m.x * 7.3);
            s.albedo = lerp(float3(0.52, 0.60, 0.33), float3(0.74, 0.66, 0.42), smoothstep(0.3, 0.7, Noise3(float3(m * 0.9, 3.0))));
            if (coast > 0.0) s.albedo = float3(0.10, 0.42, 0.62);
            float road = min(abs(m.y - 1.30 - 0.42 * sin(m.x * 1.7)), abs(m.x + 0.35 - 0.35 * sin(m.y * 2.0)));
            if (coast < -0.05 && road < 0.055) s.albedo = float3(0.86, 0.26, 0.04);
            if (abs(m.x) > 2.10 || abs(m.y - 1.55) > 1.40) s.albedo = 0.86;
            s.rough = 0.75;
        }
        else if (id == C_ENAMEL)
        {
            // Wide quiet rays, lighter in the middle: the thing before it is what is looked at.
            float ray = smoothstep(-0.25, 0.25, cos(atan2(t.x, t.y) * 12.0));
            s.albedo = lerp(float3(0.020, 0.070, 0.135), float3(0.028, 0.098, 0.180), ray) * (1.55 - 0.80 * length(t.xy) / 1.7);
            s.f0 = 0.06;
            s.rough = 0.16;
        }
        else if (id == C_RIM)
        {
            // Bronze, silver, gold.
            if (_Token == T_PLATE) { s.albedo = float3(0.60, 0.200, 0.060); s.f0 = float3(0.26, 0.12, 0.05); }
            else if (_Token == T_PLATE + 1) { s.albedo = float3(0.66, 0.72, 0.80); s.f0 = float3(0.20, 0.22, 0.25); }
            else { s.albedo = float3(0.92, 0.38, 0.022); s.f0 = 0.18; s.emit = float3(0.08, 0.030, 0.0); }
            // Turned metal: the light runs round it in two broad bands.
            float band = 0.5 + 0.5 * cos(2.0 * (atan2(t.x, t.y) + 0.70));
            s.albedo *= 0.62 + 0.95 * band * band;
            s.rough = 0.24;
        }
        else if (id == C_LAMPA) { s.albedo = float3(0.8, 0.35, 0.05); s.emit = float3(2.6, 1.1, 0.12); }
        if (id == C_WHITE || id == C_RED || id == C_BLUE || id == C_CREAM || id == C_ORANGE || id == C_YELLOW) s.rough = 0.22;
        s.albedo *= grain;
        // The week's container glows from inside.
        if (_Token == T_DAY7 && t.z > -0.55 && t.z < 2.9 && abs(t.x) < 1.67 && t.y < 3.2)
            s.emit += s.albedo * float3(1.45, 1.05, 0.55) * 0.75;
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
