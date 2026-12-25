// "Akşam Seferi": the shapes the evening studio draws, as distance functions (editor only, never in a player).
// Metres, y up. Nothing here is taken from another game or a real brand.
#ifndef EVENING_SHAPES
#define EVENING_SHAPES

#define PI 3.14159265

// ----- Chance and noise -----

uint Pcg(uint v)
{
    uint s = v * 747796405u + 2891336453u;
    uint w = ((s >> ((s >> 28u) + 4u)) ^ s) * 277803737u;
    return (w >> 22u) ^ w;
}

static uint _seed;

float Rand()
{
    _seed = Pcg(_seed);
    return float(_seed & 0xFFFFFFu) / 16777216.0;
}

float2 Rand2() { return float2(Rand(), Rand()); }

float Hash1(float n) { return frac(sin(n * 127.1) * 43758.5453); }

float Hash2(float2 p)
{
    uint2 q = uint2(int2(floor(p)));
    return float(Pcg(q.x * 1597334677u ^ Pcg(q.y * 3812015801u)) & 0xFFFFFFu) / 16777216.0;
}

float Hash3(float3 p)
{
    uint3 q = uint3(int3(floor(p)));
    return float(Pcg(q.x * 1597334677u ^ Pcg(q.y * 3812015801u ^ Pcg(q.z * 2798796415u))) & 0xFFFFFFu) / 16777216.0;
}

float Noise2(float2 p)
{
    float2 i = floor(p);
    float2 f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash2(i), Hash2(i + float2(1, 0)), f.x), lerp(Hash2(i + float2(0, 1)), Hash2(i + float2(1, 1)), f.x), f.y);
}

float Noise3(float3 p)
{
    float3 i = floor(p);
    float3 f = p - i;
    f = f * f * (3.0 - 2.0 * f);
    float a = lerp(lerp(Hash3(i), Hash3(i + float3(1, 0, 0)), f.x), lerp(Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)), f.x), f.y);
    float b = lerp(lerp(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), f.x), lerp(Hash3(i + float3(0, 1, 1)), Hash3(i + float3(1, 1, 1)), f.x), f.y);
    return lerp(a, b, f.z);
}

float Fbm2(float2 p, int octaves)
{
    float a = 0.5, s = 0.0;
    [loop] for (int i = 0; i < octaves; i++)
    {
        s += a * Noise2(p);
        p = float2(p.x * 1.6 + p.y * 1.2, p.y * 1.6 - p.x * 1.2) + 17.3;
        a *= 0.5;
    }
    return s;
}

float Fbm3(float3 p, int octaves)
{
    float a = 0.5, s = 0.0;
    [loop] for (int i = 0; i < octaves; i++)
    {
        s += a * Noise3(p);
        p = p * 2.03 + 11.7;
        a *= 0.5;
    }
    return s;
}

// Distance to the nearest of one point per cell: clumps of leaves.
float Cells3(float3 p)
{
    float3 i = floor(p);
    float3 f = p - i;
    float best = 9.0;
    [loop] for (int z = -1; z <= 1; z++)
    [loop] for (int y = -1; y <= 1; y++)
    [loop] for (int x = -1; x <= 1; x++)
    {
        float3 c = float3(x, y, z);
        float3 o = float3(Hash3(i + c), Hash3(i + c + 31.0), Hash3(i + c + 57.0));
        float3 d = c + o - f;
        best = min(best, dot(d, d));
    }
    return sqrt(best);
}

// ----- Solids -----

float2 Rot(float2 p, float a) { float s, c; sincos(a, s, c); return float2(c * p.x - s * p.y, s * p.x + c * p.y); }

float Smin(float a, float b, float k) { float h = max(k - abs(a - b), 0.0) / k; return min(a, b) - h * h * k * 0.25; }
float Smax(float a, float b, float k) { return -Smin(-a, -b, k); }

float Box(float3 p, float3 h, float r)
{
    float3 q = abs(p) - h + r;
    return length(max(q, 0.0)) + min(max(q.x, max(q.y, q.z)), 0.0) - r;
}

float Rect(float2 p, float2 h, float r)
{
    float2 q = abs(p) - h + r;
    return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
}

// A flat shape d drawn out over a half height, its edge rounded by r.
float Extrude(float d, float y, float h, float r)
{
    float2 w = float2(d + r, abs(y) - h + r);
    return min(max(w.x, w.y), 0.0) + length(max(w, 0.0)) - r;
}

float CylinderX(float3 p, float radius, float half_, float r)
{
    return Extrude(length(p.yz) - radius, p.x, half_, r);
}

float CylinderY(float3 p, float radius, float half_, float r)
{
    return Extrude(length(p.xz) - radius, p.y, half_, r);
}

float Capsule(float3 p, float3 a, float3 b, float r)
{
    float3 pa = p - a, ba = b - a;
    float h = saturate(dot(pa, ba) / dot(ba, ba));
    return length(pa - ba * h) - r;
}

float2 Nearer(float2 a, float2 b) { return a.x < b.x ? a : b; }

// ----- What things are made of -----

#define M_GROUND 1
#define M_SEA 2
#define M_PAINT 10
#define M_GLASS 11
#define M_PLASTIC 12
#define M_CHROME 13
#define M_RUBBER 14
#define M_WALL 15
#define M_HEADLAMP 16
#define M_AMBER 17
#define M_TAIL 18
#define M_STEEL 19
#define M_CYAN 20
#define M_RIM 21
#define M_WOOD 30
#define M_STONE 31
#define M_TILE 32
#define M_WINDOW 33
#define M_FRAME 34
#define M_RAIL 40
#define M_POLE 41
#define M_LAMP 42
#define M_LEAF 50
#define M_NEEDLE 51
#define M_BARK 52
#define M_PETAL 53
#define M_STUDIO 60
#define M_PLASTER 70
#define M_SHUTTER 71
#define M_SAIL 72
#define M_THATCH 73
#define M_TUFF 74
#define M_CAP 75
#define M_BALLOON 76
#define M_BASKET 77
#define M_HULL 78

// ----- The LogistiCore truck -----
// Truck space: +z ahead, x across, the bumper's front at z = 0, the wheels on y = 0. 2.5 m wide, 3.95 m high.

#define TRUCK_REAR -14.55
#define TRUCK_FRONT_AXLE -1.42
#define TRUCK_REAR_AXLE -5.05

float2 Wheel(float3 p, float half_, bool dual)
{
    // p: the wheel's middle, x away from the truck.
    float r = length(p.yz);
    float d = CylinderX(p, 0.52, half_, 0.075);
    // Grooves round the tread and a step in the side wall.
    d += 0.008 * smoothstep(0.02, 0.0, abs(frac(p.x * 11.0) - 0.5) - 0.36) * step(0.49, r);
    d = max(d, -Extrude(abs(r - 0.42) - 0.012, p.x - half_, 0.012, 0.004));
    float2 tyre = float2(d, M_RUBBER);
    // The rim: a dish, a hub and ten bolts; in on a driven wheel, out on a front one.
    float dish = CylinderX(p - float3(half_ - 0.05, 0, 0), 0.335, 0.075, 0.02);
    float hollow = dual ? 0.10 : 0.055;
    dish = Smax(dish, -CylinderX(p - float3(half_ + 0.03, 0, 0), 0.285, hollow, 0.03), 0.02);
    float a = atan2(p.z, p.y);
    float k = 2.0 * PI / 10.0;
    float2 b = Rot(p.yz, -k * floor(a / k + 0.5));
    dish = max(dish, -CylinderX(float3(p.x - half_, b.x - 0.235, b.y), 0.035, 0.4, 0.01));
    dish = min(dish, CylinderX(p - float3(half_ - 0.03, 0, 0), 0.115, 0.075, 0.03));
    dish = min(dish, CylinderX(float3(p.x - half_ + 0.02, b.x - 0.165, b.y), 0.018, 0.055, 0.006));
    return Nearer(tyre, float2(dish, M_RIM));
}

float CabPlan(float2 xz, float half_, float back, float front, float r)
{
    float2 c = float2(0.0, (back + front) * 0.5);
    return Rect(xz - c, float2(half_, (front - back) * 0.5), r);
}

// Which part of the truck is drawn: 0 all of it, 1 the cab, 2 the trailer with the chassis under it (the map turns the two
// separately), 3 a trailer standing on its own legs, 4 all of it with the cab tipped forward over the engine.
static int _half = 0;

#define TIP 0.86

// A point where it would be with the cab down again.
float3 CabDown(float3 p)
{
    float s, c;
    sincos(TIP, s, c);
    float2 v = p.yz - float2(0.95, 0.02);
    return float3(p.x, 0.95 + c * v.x + s * v.y, 0.02 - s * v.x + c * v.y);
}

float2 Truck(float3 p)
{
    float bound = _half == 4 ? Box(p - float3(0, 2.3, -5.6), float3(1.8, 2.7, 9.3), 0.0) : Box(p - float3(0, 2.0, TRUCK_REAR * 0.5), float3(1.8, 2.1, 7.5), 0.0);
    if (bound > 0.8)
        return float2(bound, M_PAINT);

    float2 r = float2(1e3, M_PAINT);
    float3 q = float3(abs(p.x), p.y, p.z);
    if (_half != 3)
    {
    // The bumper and the lamps stay with the frame when the cab is tipped.
    float3 b = p;
    float3 u = q;
    if (_half == 4)
    {
        p = CabDown(p);
        q = float3(abs(p.x), p.y, p.z);
    }

    // --- Cab shell: a rounded plan, a raked windscreen, a high roof with a wind deflector. ---
    float shell = Extrude(CabPlan(p.xz, 1.235, -2.34, 0.0, 0.26), p.y - 1.98, 1.42, 0.10);
    float rake = 0.20;
    shell = Smax(shell, dot(p.yz - float2(1.98, 0.0), float2(sin(rake), cos(rake))), 0.10);
    float roof = Extrude(CabPlan(p.xz, 1.17, -2.42, -0.30, 0.34), p.y - 3.30, 0.62, 0.14);
    roof = Smax(roof, dot(p.yz - float2(3.22, -0.34), normalize(float2(0.72, 0.62))), 0.22);
    float cab = Smin(shell, roof, 0.16);

    // Below the belt the front stands a little proud: the bumper, with a dark chin.
    float bumper = Extrude(CabPlan(b.xz, 1.262, -0.86, 0.075, 0.24), b.y - 0.72, 0.36, 0.07);
    float chin = Extrude(CabPlan(b.xz, 1.22, -0.8, 0.02, 0.24), b.y - 0.36, 0.13, 0.05);

    // Wheel arch and the steps up to the door.
    float arch = CylinderX(p - float3(0, 0.52, TRUCK_FRONT_AXLE), 0.70, 3.0, 0.02);
    arch = max(arch, 0.62 - q.x);
    cab = Smax(cab, -arch, 0.03);
    cab = Smax(cab, -(p.y - 0.62), 0.05);
    bumper = Smax(bumper, -max(CylinderX(b - float3(0, 0.52, TRUCK_FRONT_AXLE), 0.70, 3.0, 0.02), 0.62 - u.x), 0.03);
    float step_ = min(Box(q - float3(1.24, 0.62, -0.57), float3(0.16, 0.10, 0.19), 0.03), Box(q - float3(1.24, 0.98, -0.60), float3(0.13, 0.10, 0.20), 0.03));
    bumper = max(bumper, -step_);
    cab = max(cab, -step_);

    // The grille: a sunk field with rounded slats.
    float slope = p.z + max(p.y - 1.98, 0.0) * tan(rake);
    float field = Rect(p.xy - float2(0, 1.42), float2(0.86, 0.40), 0.09);
    float sunk = max(field, abs(slope) - 0.075);
    cab = Smax(cab, -sunk, 0.015);
    float lower = max(Rect(b.xy - float2(0, 0.66), float2(0.62, 0.17), 0.06), abs(b.z - 0.05) - 0.07);
    bumper = Smax(bumper, -lower, 0.015);
    float row = (frac((p.y - 1.42) / 0.135 + 0.5) - 0.5) * 0.135;
    float slat = max(Rect(float2(row, p.z + 0.05), float2(0.036, 0.045), 0.02), field + 0.015);
    float row2 = (frac((b.y - 0.66) / 0.11 + 0.5) - 0.5) * 0.11;
    slat = min(slat, max(Rect(float2(row2, b.z - 0.02), float2(0.02, 0.03), 0.012), Rect(b.xy - float2(0, 0.66), float2(0.62, 0.17), 0.06) + 0.01));
    float back = Box(p - float3(0, 1.2, -0.13), float3(0.95, 0.75, 0.05), 0.01);

    // Panel gaps: the door, the front flap, the bumper.
    float gaps = 9.0;
    float door = Rect(p.zy - float2(-1.12, 1.98), float2(0.66, 0.98), 0.12);
    gaps = min(gaps, max(abs(door) - 0.009, 1.0 - q.x));
    float flap = Rect(p.xy - float2(0, 1.50), float2(1.0, 0.52), 0.10);
    gaps = min(gaps, max(abs(flap) - 0.009, -0.35 - p.z));
    cab = max(cab, -max(gaps, -cab - 0.022));

    r = float2(cab, M_PAINT);
    r = Nearer(r, float2(bumper, M_PAINT));
    r = Nearer(r, float2(chin, M_PLASTIC));
    r = Nearer(r, float2(slat, M_PLASTIC));
    r = Nearer(r, float2(back, M_PLASTIC));
    // One thin line of the company's cyan along the grille's top.
    r = Nearer(r, float2(Box(p - float3(0, 1.865, 0.005), float3(0.80, 0.014, 0.012), 0.008), M_CYAN));

    // Headlamps: a dark housing let into the bumper's corner, two lenses and a daylight strip.
    float3 h = u - float3(0.985, 0.84, 0.0);
    h.xz = Rot(h.xz, -0.32);
    float house = Box(h - float3(0, 0, 0.0), float3(0.235, 0.135, 0.07), 0.05);
    r = Nearer(r, float2(house, M_PLASTIC));
    float lens = min(length(h - float3(-0.10, 0.0, 0.03)) - 0.078, length(h - float3(0.085, 0.0, 0.02)) - 0.072);
    lens = min(lens, Box(h - float3(0.0, -0.105, 0.062), float3(0.19, 0.013, 0.012), 0.008));
    r = Nearer(r, float2(lens, M_HEADLAMP));
    float fog = CylinderY(float3(u.x - 0.86, b.z - 0.062, b.y - 0.47), 0.05, 0.02, 0.01);
    r = Nearer(r, float2(fog, M_CHROME));
    r = Nearer(r, float2(Box(u - float3(1.255, 0.86, -0.12), float3(0.012, 0.045, 0.07), 0.01), M_AMBER));

    // The sun visor, the roof's lamps and the wipers.
    float3 v = p - float3(0, 3.02, -0.10);
    v.yz = Rot(v.yz, 0.34);
    float visor = Box(v, float3(1.10, 0.085, 0.10), 0.035);
    r = Nearer(r, float2(visor, M_PLASTIC));
    float lamp = 9.0;
    lamp = min(lamp, Box(q - float3(0.0, 3.60, -0.62), float3(0.07, 0.022, 0.05), 0.015));
    lamp = min(lamp, Box(q - float3(0.42, 3.60, -0.63), float3(0.07, 0.022, 0.05), 0.015));
    lamp = min(lamp, Box(q - float3(0.80, 3.58, -0.66), float3(0.07, 0.022, 0.05), 0.015));
    r = Nearer(r, float2(lamp, M_AMBER));
    float wiper = min(Capsule(p, float3(0.12, 2.06, 0.02), float3(0.72, 2.34, -0.04), 0.013), Capsule(p, float3(-0.78, 2.06, 0.02), float3(-0.16, 2.34, -0.04), 0.013));
    r = Nearer(r, float2(wiper, M_PLASTIC));

    // Mirrors on their arms.
    float3 m = q - float3(1.50, 2.52, 0.02);
    float mirror = Box(m, float3(0.115, 0.27, 0.075), 0.055);
    mirror = Smin(mirror, Box(q - float3(1.49, 2.13, 0.02), float3(0.105, 0.105, 0.07), 0.05), 0.04);
    mirror = min(mirror, Capsule(q, float3(1.15, 2.90, -0.22), float3(1.46, 2.84, 0.0), 0.024));
    mirror = min(mirror, Capsule(q, float3(1.18, 2.06, -0.12), float3(1.44, 2.12, 0.0), 0.024));
    r = Nearer(r, float2(mirror, M_PLASTIC));
    // Door handle.
    r = Nearer(r, float2(Box(q - float3(1.245, 1.84, -1.62), float3(0.018, 0.022, 0.10), 0.012), M_PLASTIC));
    // Fender lip and the steps' treads.
    float lip = max(abs(length(p.yz - float2(0.52, TRUCK_FRONT_AXLE)) - 0.705) - 0.022, abs(q.x - 1.21) - 0.055);
    lip = max(lip, 0.50 - p.y);
    r = Nearer(r, float2(lip - 0.008, M_PLASTIC));
    r = Nearer(r, float2(Box(q - float3(1.20, 0.54, -0.57), float3(0.08, 0.012, 0.18), 0.006), M_CHROME));
    r = Nearer(r, float2(Box(q - float3(1.18, 0.90, -0.60), float3(0.07, 0.012, 0.18), 0.006), M_CHROME));

    // Side fairings behind the cab.
    float fair = Box(q - float3(1.195, 2.22, -2.62), float3(0.03, 1.50, 0.30), 0.03);
    r = Nearer(r, float2(fair, M_PAINT));

    p = b;
    q = u;
    if (_half == 4)
    {
        // What the cab hides: the engine, its cooler and pipes, the ram that holds the cab up.
        float block = Box(p - float3(0, 1.28, -1.30), float3(0.34, 0.40, 0.74), 0.05);
        block = min(block, Box(p - float3(0, 0.95, -1.30), float3(0.24, 0.22, 0.62), 0.05));
        r = Nearer(r, float2(block, M_STEEL));
        float head = (frac((p.z + 1.30) / 0.235 + 0.5) - 0.5) * 0.235;
        float covers = max(Box(float3(p.x, p.y - 1.74, head), float3(0.25, 0.075, 0.098), 0.03), abs(p.z + 1.30) - 0.70);
        r = Nearer(r, float2(covers, M_CHROME));
        r = Nearer(r, float2(Box(p - float3(0, 1.30, -0.36), float3(0.66, 0.52, 0.07), 0.04) + 0.008 * smoothstep(0.35, 0.6, abs(frac(p.y / 0.05) - 0.5) * 2.0), M_PLASTIC));
        float pipe = Capsule(p, float3(0.40, 1.62, -1.62), float3(0.58, 1.86, -0.92), 0.075);
        pipe = min(pipe, Capsule(p, float3(0.58, 1.86, -0.92), float3(0.52, 1.72, -0.40), 0.075));
        pipe = min(pipe, CylinderX(p - float3(0.46, 1.34, -1.72), 0.15, 0.12, 0.04));
        pipe = min(pipe, Capsule(p, float3(-0.42, 1.50, -1.90), float3(-0.52, 1.74, -0.42), 0.055));
        r = Nearer(r, float2(pipe, M_CHROME));
        r = Nearer(r, float2(Capsule(q, float3(0.52, 1.02, -2.10), float3(0.52, 1.86, -0.62), 0.035), M_CHROME));
        r = Nearer(r, float2(Capsule(q, float3(0.52, 1.02, -2.10), float3(0.52, 1.44, -1.36), 0.060), M_STEEL));
    }

    // --- Tractor chassis: rails, tank, rear mudguards. ---
    float rails = Box(q - float3(0.42, 0.92, -3.4), float3(0.07, 0.13, 2.9), 0.02);
    rails = min(rails, Box(p - float3(0, 0.55, TRUCK_FRONT_AXLE), float3(0.9, 0.07, 0.09), 0.03));
    rails = min(rails, Box(p - float3(0, 0.55, TRUCK_REAR_AXLE), float3(0.9, 0.09, 0.12), 0.04));
    rails = min(rails, Box(p - float3(0, 1.08, -4.9), float3(0.45, 0.05, 0.5), 0.03));
    r = Nearer(r, float2(rails, M_STEEL));
    float tank = Box(q - float3(0.93, 0.74, -3.18), float3(0.29, 0.31, 0.72), 0.13);
    float strap = max(abs(abs(p.z + 3.18) - 0.42) - 0.03, tank - 0.012);
    r = Nearer(r, float2(tank, M_CHROME));
    r = Nearer(r, float2(strap, M_STEEL));
    float guard_ = abs(length(p.yz - float2(0.52, TRUCK_REAR_AXLE)) - 0.63) - 0.014;
    guard_ = max(guard_, max(abs(q.x - 0.95) - 0.29, 0.62 - p.y));
    r = Nearer(r, float2(guard_, M_PLASTIC));

    if (_half == 1)
    {
        r = Nearer(r, Wheel(float3(q.x - 1.03, p.y - 0.52, p.z - TRUCK_FRONT_AXLE), 0.165, false));
        r.x = max(r.x, -2.96 - p.z);
        return r;
    }

    if (_half == 2)
        r.x = max(r.x, p.z + 2.96);
    }

    // --- Trailer: a tall box with rails, ribs and rounded front corners. ---
    float3 t = p - float3(0, 2.60, (-2.98 + TRUCK_REAR) * 0.5);
    float halfLong = (-2.98 - TRUCK_REAR) * 0.5;
    float body = Extrude(Rect(t.xz, float2(1.275, halfLong), 0.09), t.y, 1.40, 0.035);
    float rib = abs(frac(p.z / 1.15) - 0.5) * 1.15;
    body += 0.006 * smoothstep(0.045, 0.03, rib) * step(abs(t.y), 1.28) * step(1.2, q.x);
    r = Nearer(r, float2(body, M_WALL));
    float edge = Extrude(Rect(t.xz, float2(1.288, halfLong + 0.012), 0.09), abs(t.y) - 1.355, 0.055, 0.02);
    r = Nearer(r, float2(edge, M_CHROME));
    float frame = Box(q - float3(0.55, 1.05, -9.0), float3(0.07, 0.14, 5.3), 0.02);
    // Side guard rails with their posts, the legs, the spare rack.
    float guards = Box(q - float3(1.20, 0.82, -7.95), float3(0.022, 0.05, 1.85), 0.015);
    guards = min(guards, Box(q - float3(1.20, 0.55, -7.95), float3(0.022, 0.05, 1.85), 0.015));
    float post = abs(frac((p.z + 7.95) / 1.7 + 0.5) - 0.5) * 1.7;
    guards = min(guards, max(max(post - 0.03, abs(q.x - 1.17) - 0.02), max(abs(p.y - 0.82) - 0.36, abs(p.z + 7.95) - 1.85)));
    r = Nearer(r, float2(guards, M_CHROME));
    frame = min(frame, Box(q - float3(0.82, 0.66, -6.45), float3(0.06, 0.50, 0.07), 0.02));
    frame = min(frame, Box(q - float3(0.82, 0.16, -6.45), float3(0.13, 0.03, 0.12), 0.02));
    frame = min(frame, Box(p - float3(0, 0.62, -12.6), float3(1.0, 0.07, 1.6), 0.03));
    frame = min(frame, Box(p - float3(0, 0.60, TRUCK_REAR + 0.05), float3(1.2, 0.07, 0.05), 0.02));
    r = Nearer(r, float2(frame, M_STEEL));
    r = Nearer(r, float2(Box(q - float3(1.0, 0.82, TRUCK_REAR - 0.02), float3(0.2, 0.06, 0.03), 0.02), M_TAIL));
    // Little amber side lamps under the box.
    float mark = abs(frac((p.z + 0.35) / 2.3) - 0.5) * 2.3;
    float side_ = Box(float3(q.x - 1.275, p.y - 1.13, mark), float3(0.02, 0.025, 0.05), 0.01);
    side_ = max(side_, max(p.z + 3.4, TRUCK_REAR + 0.4 - p.z));
    r = Nearer(r, float2(side_, M_AMBER));
    // Three trailer mudguards.
    float az = p.z + 12.6;
    float axle = az - 1.32 * clamp(round(az / 1.32), -1.0, 1.0);
    float cover = abs(length(float2(p.y - 0.52, axle)) - 0.60) - 0.012;
    cover = max(cover, max(abs(q.x - 1.02) - 0.23, 0.72 - p.y));
    r = Nearer(r, float2(cover, M_PLASTIC));

    // --- Wheels. ---
    if (_half == 3)
    {
        // On its legs, let down to the ground.
        r = Nearer(r, float2(Box(q - float3(0.82, 0.36, -6.45), float3(0.045, 0.36, 0.05), 0.01), M_CHROME));
        r = Nearer(r, float2(Box(q - float3(0.82, 0.03, -6.45), float3(0.16, 0.03, 0.15), 0.02), M_STEEL));
        return Nearer(r, Wheel(float3(q.x - 1.02, p.y - 0.52, axle), 0.19, false));
    }
    if (_half == 2)
    {
        r = Nearer(r, Wheel(float3(q.x - 0.93, p.y - 0.52, p.z - TRUCK_REAR_AXLE), 0.29, true));
        return Nearer(r, Wheel(float3(q.x - 1.02, p.y - 0.52, axle), 0.19, false));
    }
    r = Nearer(r, Wheel(float3(q.x - 1.03, p.y - 0.52, p.z - TRUCK_FRONT_AXLE), 0.165, false));
    r = Nearer(r, Wheel(float3(q.x - 0.93, p.y - 0.52, p.z - TRUCK_REAR_AXLE), 0.29, true));
    r = Nearer(r, Wheel(float3(q.x - 1.02, p.y - 0.52, axle), 0.19, false));
    return r;
}

// ----- A Black Sea house: stone below, timber above, a wide tiled roof, a balcony to the sea -----
// House space: the front is -z, the door side +x; its foot at y = 0.

float2 House(float3 p)
{
    float bound = Box(p - float3(0, 4.2, 0), float3(7.0, 5.0, 6.4), 0.0);
    if (bound > 1.2)
        return float2(bound, M_WOOD);

    float2 r = float2(Box(p - float3(0, 0.2, 0.3), float3(4.4, 1.7, 3.3), 0.08), M_STONE);
    // Timber storey, a little wider than its base.
    float body = Box(p - float3(0, 3.45, 0), float3(4.7, 1.65, 3.6), 0.05);
    float plank = abs(frac(p.y / 0.24) - 0.5);
    body += 0.018 * smoothstep(0.38, 0.5, plank);

    // Windows: sunk panes with frames, on the front and the right side.
    float fx = p.x;
    float cell = clamp(round((fx + 0.75) / 1.62), -2.0, 2.0) * 1.62 - 0.75;
    float2 w = float2(fx - cell, p.y - 3.55);
    float front = max(Rect(w, float2(0.46, 0.68), 0.02), abs(p.z + 3.6) - 0.16);
    float sz = p.z - clamp(round(p.z / 2.1), -1.0, 1.0) * 2.1;
    float sideWin = max(Rect(float2(sz, p.y - 3.55), float2(0.46, 0.68), 0.02), abs(abs(p.x) - 4.7) - 0.16);
    float holes = min(front, sideWin);
    body = max(body, -holes);
    r = Nearer(r, float2(body, M_WOOD));
    float pane = max(Box(p - float3(0, 3.55, 0), float3(4.60, 0.9, 3.50), 0.01), min(Rect(w, float2(0.5, 0.72), 0.02), Rect(float2(sz, p.y - 3.55), float2(0.5, 0.72), 0.02)));
    r = Nearer(r, float2(pane, M_WINDOW));
    // Frames and cross bars.
    float bars = max(max(Rect(w, float2(0.56, 0.78), 0.02), -Rect(w, float2(0.45, 0.67), 0.02)), abs(p.z + 3.62) - 0.05);
    bars = min(bars, max(min(abs(w.x) - 0.022, abs(w.y - 0.18) - 0.022), max(Rect(w, float2(0.46, 0.68), 0.02), abs(p.z + 3.56) - 0.03)));
    float2 ws = float2(sz, p.y - 3.55);
    bars = min(bars, max(max(Rect(ws, float2(0.56, 0.78), 0.02), -Rect(ws, float2(0.45, 0.67), 0.02)), abs(abs(p.x) - 4.72) - 0.05));
    bars = min(bars, max(min(abs(ws.x) - 0.022, abs(ws.y - 0.18) - 0.022), max(Rect(ws, float2(0.46, 0.68), 0.02), abs(abs(p.x) - 4.66) - 0.03)));
    r = Nearer(r, float2(bars, M_FRAME));

    // The balcony along the front: floor, posts, rail.
    float porch = Box(p - float3(0, 1.88, -4.35), float3(4.85, 0.09, 0.95), 0.03);
    float px = p.x - clamp(round(p.x / 2.35), -2.0, 2.0) * 2.35;
    porch = min(porch, Box(float3(px, p.y - 3.4, p.z + 5.15), float3(0.075, 1.55, 0.075), 0.02));
    porch = min(porch, Box(p - float3(0, 2.80, -5.15), float3(4.8, 0.05, 0.06), 0.02));
    float bx = (frac(p.x / 0.26) - 0.5) * 0.26;
    porch = min(porch, max(Box(float3(bx, p.y - 2.35, p.z + 5.15), float3(0.028, 0.45, 0.028), 0.008), abs(p.x) - 4.8));
    porch = min(porch, Capsule(float3(abs(p.x), p.y, p.z), float3(3.9, 0.3, -3.2), float3(3.9, 1.8, -5.1), 0.09));
    r = Nearer(r, float2(porch, M_FRAME));

    // The hipped roof with a wide overhang and rows of tiles.
    float2 o = float2(5.6, 5.75);
    float3 q = float3(p.x, p.y - 5.05, p.z + 0.75);
    float2 a = abs(q.xz);
    float hip = max((a.x - o.x) * 0.50 + q.y * 0.86, (a.y - o.y) * 0.46 + q.y * 0.89);
    float under = max((a.x - o.x) * 0.50 + (q.y + 0.24) * 0.86, (a.y - o.y) * 0.46 + (q.y + 0.24) * 0.89);
    float roof = max(max(hip, -under), -q.y - 0.12);
    float tiles = frac(q.y * 3.6);
    roof += 0.035 * tiles - 0.02 * abs(sin((a.x * 0.86 > a.y ? q.z : q.x) * 9.0));
    r = Nearer(r, float2(roof * 0.85, M_TILE));
    r = Nearer(r, float2(Box(p - float3(1.9, 7.1, 0.2), float3(0.38, 1.0, 0.38), 0.04), M_STONE));
    r = Nearer(r, float2(Box(p - float3(1.9, 8.15, 0.2), float3(0.5, 0.09, 0.5), 0.03), M_STONE));
    return r;
}

// ----- Trees and plants, each on its foot at the origin; seed picks one of many -----

// A spruce: tiers of drooping branches round a trunk. 1 unit high in the box -> scaled by the caller.
float2 Spruce(float3 p, float height, float radius, float seed, int detail)
{
    float bound = max(length(p.xz) - radius * 1.15, max(-p.y - 0.1, p.y - height * 1.03));
    if (bound > 0.5)
        return float2(bound, M_NEEDLE);

    float t = saturate(p.y / height);
    float a = atan2(p.z, p.x);
    float lean = Hash1(seed) * 6.28;
    float tiers = 8.0 + floor(Hash1(seed + 3.0) * 3.0);
    float2 r = float2(9.0, M_NEEDLE);
    float rho = length(p.xz);
    // Two neighbouring tiers count at any height; branches hang down and their tips turn up a little.
    [loop] for (int i = 0; i < 3; i++)
    {
        float tier = floor(t * tiers + rho / radius * 0.55) + i - 1;
        if (tier < 0.0 || tier >= tiers)
            continue;
        float h01 = (tier + 0.62) / tiers;
        float reach = radius * pow(max(1.0 - h01, 0.0), 0.82) * (0.86 + 0.28 * Hash1(seed + tier * 7.7)) + 0.07;
        float n = 7.0 + floor(Hash1(seed + tier * 3.1) * 4.0);
        float turn = Hash1(seed + tier * 5.3) * 6.28 + lean;
        float k = 6.2831 / n;
        float sector = floor((a + turn) / k + 0.5);
        float da = (a + turn) - sector * k;
        float branch = reach * (0.78 + 0.34 * Hash1(sector + tier * 13.0 + seed));
        float along = rho / branch;
        float y0 = h01 * height + 0.10 * height / tiers - along * branch * 0.42 + along * along * branch * 0.12;
        float wide = 0.62 * k * rho * (1.0 - 0.75 * along * along) + 0.03;
        float2 c = float2(da * rho / max(wide, 0.02), (p.y - y0) / (0.12 * height / tiers * (1.4 - along) + 0.05));
        float d = (length(c) - 1.0) * min(wide, 0.12 * height / tiers * (1.4 - along) + 0.05);
        d = max(d, rho - branch);
        r.x = min(r.x, d);
    }

    float core = rho - radius * 0.34 * pow(1.0 - t, 1.1);
    core = max(core, height * 0.10 - p.y);
    r.x = Smin(r.x, core, 0.10);
    if (detail > 0)
        r.x += (Noise3(p * 9.0 + seed) - 0.5) * 0.13 + (Noise3(p * 23.0 + seed) - 0.5) * 0.06;
    else
        r.x += (Noise3(p * 5.0 + seed) - 0.5) * 0.12;
    r.x = max(r.x, p.y - height);
    float trunk = max(rho - 0.028 * height * (1.05 - t), p.y - height * 0.9);
    return Nearer(float2(r.x * 0.6, M_NEEDLE), float2(trunk * 0.9, M_BARK));
}

// A crown of leaf clumps: balls in an egg shape, frayed into leaves.
float Leaves(float3 p, float seed, float clump, float leaf, float fray)
{
    float c = Cells3(p * clump + seed * 3.1);
    float d = (c - 0.62) * fray / clump * 1.5;
    d += (Noise3(p * leaf + seed) - 0.5) * 1.1 / leaf + (Noise3(p * leaf * 2.3 + seed) - 0.5) * 0.7 / leaf;
    return d;
}

float2 Broadleaf(float3 p, float height, float radius, float seed)
{
    float bound = max(length(p.xz) - radius * 1.2, max(-p.y - 0.1, p.y - height * 1.08));
    if (bound > 0.6)
        return float2(bound, M_LEAF);

    float d = 9.0;
    float mid = height * 0.64;
    [loop] for (int i = 0; i < 11; i++)
    {
        float a = i * 2.39996 + seed * 5.0;
        float v = (i + 0.5) / 11.0;
        float ring = sin(PI * (0.10 + 0.80 * v));
        float3 c = float3(cos(a) * ring * radius * 0.60, height * (0.36 + 0.50 * v), sin(a) * ring * radius * 0.60);
        c.xz += (float2(Hash1(seed + i), Hash1(seed + i * 1.7)) - 0.5) * radius * 0.35;
        float s = radius * (0.40 + 0.20 * Hash1(seed * 1.3 + i * 2.1)) * (1.05 - 0.30 * v);
        d = Smin(d, length((p - c) * float3(1, 1.12, 1)) - s, radius * 0.16);
    }

    d = Smin(d, length((p - float3(0, mid, 0)) * float3(1, 0.86, 1)) - radius * 0.58, radius * 0.2);
    d += Leaves(p, seed, 2.3 / radius * 1.5, 9.0, 0.62);
    float2 r = float2(d * 0.55, M_LEAF);
    float2 bend = p.xz - float2(sin(p.y * 0.9 + seed), cos(p.y * 0.7 + seed)) * 0.06;
    float trunk = max(length(bend) - 0.055 * radius * (1.9 - p.y / height) - 0.05 * exp(-max(p.y, 0.0) * 4.0), max(p.y - height * 0.7, -0.05 - p.y));
    r = Nearer(r, float2(trunk * 0.8, M_BARK));
    return r;
}

// A poplar: a tall flame of upright branches.
float2 Poplar(float3 p, float height, float radius, float seed)
{
    float bound = max(length(p.xz) - radius * 1.2, max(-p.y - 0.1, p.y - height * 1.05));
    if (bound > 0.6)
        return float2(bound, M_LEAF);

    float d = 9.0;
    [loop] for (int i = 0; i < 9; i++)
    {
        float v = (i + 0.5) / 9.0;
        float a = i * 2.39996 + seed * 3.0;
        float wide = radius * (0.30 + 0.75 * sin(PI * pow(saturate(0.12 + 0.80 * v), 0.72))) * 0.62;
        float3 c = float3(cos(a) * wide * 0.55, height * (0.22 + 0.66 * v), sin(a) * wide * 0.55);
        float s = wide * (0.86 + 0.25 * Hash1(seed + i * 3.3));
        d = Smin(d, (length((p - c) * float3(1, 0.40, 1)) - s) * 0.8, radius * 0.18);
    }

    float tip = length((p - float3(0, height * 0.90, 0)) * float3(1, 0.28, 1)) - radius * 0.24;
    d = Smin(d, tip * 0.7, radius * 0.18);
    float3 q = p * float3(1, 0.52, 1);
    d += Leaves(q, seed, 2.6 / radius, 8.0, 0.55);
    float2 r = float2(d * 0.5, M_LEAF);
    float trunk = max(length(p.xz) - 0.10 * radius * (1.5 - p.y / height) - 0.05 * exp(-max(p.y, 0.0) * 4.0), max(p.y - height * 0.5, -0.05 - p.y));
    r = Nearer(r, float2(trunk * 0.8, M_BARK));
    return r;
}

// A round, uneven shrub; petals show where they are asked for.
float2 Shrub(float3 p, float3 size, float seed, float petals)
{
    float bound = Box(p - float3(0, size.y * 0.5, 0), float3(size.x * 0.62, size.y * 0.62, size.z * 0.62), 0.0);
    if (bound > 0.4)
        return float2(bound, M_LEAF);

    float d = 9.0;
    [loop] for (int i = 0; i < 8; i++)
    {
        float3 c = (float3(Hash1(seed + i), 0.0, Hash1(seed + i * 2.7)) - float3(0.5, 0, 0.5)) * size * 0.74;
        float away = saturate(length(c.xz / size.xz) * 1.6);
        float s = size.y * lerp(0.50, 0.30, away) * (0.85 + 0.35 * Hash1(seed + i * 4.1));
        c.y = s * 0.72 + size.y * 0.22 * (1.0 - away);
        d = Smin(d, length(p - c) - s, 0.07);
    }

    d += Leaves(p, seed, 5.2, 15.0, 0.95);
    d = max(d, -p.y);
    float2 r = float2(d * 0.55, M_LEAF);
    if (petals > 0.0)
    {
        // Little blossoms sitting on the leaves.
        float3 q = p * 11.5;
        float3 i0 = floor(q);
        float best = 9.0;
        [loop] for (int z = -1; z <= 1; z++)
        [loop] for (int y = -1; y <= 1; y++)
        [loop] for (int x = -1; x <= 1; x++)
        {
            float3 c = i0 + float3(x, y, z);
            if (Hash3(c + seed * 11.0) > petals)
                continue;
            float3 o = c + 0.2 + 0.6 * float3(Hash3(c + 3.0), Hash3(c + 5.0), Hash3(c + 9.0));
            best = min(best, length(q - o) - 0.46);
        }

        float bloom = max(best / 11.5, abs(d - 0.012) - 0.05);
        r = Nearer(r, float2(bloom * 0.6, M_PETAL));
    }

    return r;
}

// Long grass: blades bent out from a foot.
float2 Tuft(float3 p, float height, float radius, float seed)
{
    float bound = Box(p - float3(0, height * 0.5, 0), float3(radius * 1.5, height * 0.62, radius * 1.5), 0.0);
    if (bound > 0.3)
        return float2(bound, M_LEAF);
    float d = 9.0;
    [loop] for (int i = 0; i < 30; i++)
    {
        float a = Hash1(seed + i * 1.37) * 6.2831;
        float2 dir = float2(cos(a), sin(a));
        float s = Hash1(seed + i * 2.91);
        float h = height * (0.45 + 0.55 * Hash1(seed + i * 4.33));
        float2 foot = dir * radius * 0.55 * s;
        float t = saturate(p.y / h);
        float2 mid = foot + dir * radius * (0.25 + 0.75 * s) * t * t;
        float w = 0.020 * (1.0 - t * 0.85);
        d = min(d, max(length(p.xz - mid) - w, p.y - h));
    }

    return float2(d * 0.7, M_LEAF);
}

// ----- Aegean: a whitewashed house, a stone windmill, a sailing boat -----

// Flat-roofed and whitewashed, blue shutters by every window. half_: half width, height, half depth; the front is -z.
float2 WhiteHouse(float3 p, float3 half_)
{
    float bound = Box(p - float3(0, half_.y * 0.5 - 1.5, 0), float3(half_.x + 0.3, half_.y * 0.5 + 2.2, half_.z + 0.3), 0.0);
    if (bound > 0.8)
        return float2(bound, M_PLASTER);

    float body = Box(p - float3(0, half_.y * 0.5 - 1.5, 0), float3(half_.x, half_.y * 0.5 + 1.5, half_.z), 0.10);
    body = Smax(body, -Box(p - float3(0, half_.y + 0.1, 0), float3(half_.x - 0.24, 0.55, half_.z - 0.24), 0.05), 0.05);
    float storeys = max(floor(half_.y / 2.9) - 1.0, 0.0);
    float y = p.y - 1.62 - 2.9 * clamp(round((p.y - 1.62) / 2.9), 0.0, storeys);
    float mx = floor(max(half_.x - 0.85, 0.0) / 2.3);
    float mz = floor(max(half_.z - 0.85, 0.0) / 2.3);
    float2 f = float2(p.x - 2.3 * clamp(round(p.x / 2.3), -mx, mx), y);
    float2 g = float2(p.z - 2.3 * clamp(round(p.z / 2.3), -mz, mz), y);
    float front = abs(p.z + half_.z);
    float side = abs(abs(p.x) - half_.x);
    float2 pane = float2(0.40, 0.62);
    float hole = min(max(Rect(f, pane, 0.03), front - 0.20), max(Rect(g, pane, 0.03), side - 0.20));
    body = max(body, -hole);
    float2 r = float2(body, M_PLASTER);
    float glass = min(max(Rect(f, pane + 0.04, 0.02), abs(p.z + half_.z - 0.20) - 0.03), max(Rect(g, pane + 0.04, 0.02), abs(abs(p.x) - half_.x + 0.20) - 0.03));
    r = Nearer(r, float2(glass, M_WINDOW));
    float bars = min(max(min(abs(f.x), abs(f.y - 0.12)) - 0.028, max(Rect(f, pane, 0.02), abs(p.z + half_.z - 0.14) - 0.03)),
        max(min(abs(g.x), abs(g.y - 0.12)) - 0.028, max(Rect(g, pane, 0.02), abs(abs(p.x) - half_.x + 0.14) - 0.03)));
    float leaf_ = min(max(Rect(float2(abs(f.x) - 0.63, f.y), float2(0.20, 0.66), 0.02), abs(p.z + half_.z + 0.03) - 0.04),
        max(Rect(float2(abs(g.x) - 0.63, g.y), float2(0.20, 0.66), 0.02), abs(abs(p.x) - half_.x - 0.03) - 0.04));
    r = Nearer(r, float2(min(bars, leaf_), M_SHUTTER));
    return r;
}

float2 Windmill(float3 p)
{
    float bound = Box(p - float3(0, 4.4, -0.6), float3(5.6, 7.6, 4.2), 0.0);
    if (bound > 0.8)
        return float2(bound, M_PLASTER);

    float rho = length(p.xz);
    float body = Extrude(rho - (3.0 - 0.10 * p.y), p.y - 1.5, 5.1, 0.12) * 0.95;
    float door = Rect(float2(p.x + 1.1, p.y - 1.15), float2(0.55, 1.10), 0.25);
    body = max(body, -max(door, abs(p.z + 2.7) - 0.35));
    float2 r = float2(body, M_PLASTER);
    r = Nearer(r, float2(max(door - 0.02, abs(p.z + 2.42) - 0.04), M_WINDOW));
    float roof = max(dot(float2(rho, p.y - 9.5), normalize(float2(3.1, 3.3))), 6.45 - p.y);
    r = Nearer(r, float2(roof - 0.03 + 0.04 * frac(p.y * 3.0), M_THATCH));

    // Eight arms with cloth furled out to one side.
    float3 q = p - float3(0, 6.7, -4.0);
    r = Nearer(r, float2(Capsule(p, float3(0, 6.7, -1.8), float3(0, 6.7, -4.25), 0.17), M_FRAME));
    float k = 2.0 * PI / 8.0;
    float a = atan2(q.x, q.y) + 0.19;
    float2 v = Rot(float2(q.x, q.y), 0.0);
    float len = length(v);
    float turned = a - k * floor(a / k + 0.35);
    float2 u = float2(sin(turned), cos(turned)) * len;
    r = Nearer(r, float2(Capsule(float3(u, q.z), float3(0, 0, 0), float3(0, 4.7, 0), 0.055), M_FRAME));
    float wide = 1.25 * saturate((u.y - 1.0) / 3.5);
    float cloth = max(max(-u.x, u.x - wide), max(1.25 - u.y, u.y - 4.55));
    cloth = max(cloth, abs(q.z + 0.10 * sin(u.x * 2.4) + 0.02) - 0.022);
    r = Nearer(r, float2(cloth * 0.7, M_SAIL));
    return r;
}

// A small sailing boat, its bow to +x; the water at y = 0.
float2 Boat(float3 p)
{
    float bound = Box(p - float3(0, 5.5, 0), float3(6.5, 7.0, 2.0), 0.0);
    if (bound > 0.8)
        return float2(bound, M_HULL);

    float t = p.x / 5.6;
    float beam = 1.45 * sqrt(saturate(1.0 - pow(abs(t * 0.92 + 0.06), 2.6)));
    float hull = max(max(abs(p.z) - beam * saturate(0.55 + 0.45 * p.y), abs(p.x) - 5.6), abs(p.y - 0.35) - 0.85 - 0.35 * max(t, 0.0));
    float2 r = float2(hull * 0.6, M_HULL);
    r = Nearer(r, float2(Box(p - float3(-1.6, 1.55, 0), float3(1.7, 0.42, 0.8), 0.08), M_WINDOW));
    r = Nearer(r, float2(Capsule(p, float3(0.6, 1, 0), float3(0.6, 12.0, 0), 0.075), M_FRAME));
    float up = (p.y - 2.3) / 9.3;
    float main_ = max(max(p.x - 0.45, -p.x - 4.4 * (1.0 - up) + 0.3), max(-up, up - 1.0) * 9.3);
    float jib = max(max(0.85 - p.x, p.x - 0.85 - 4.2 * (1.0 - up * 1.12)), -up * 9.3);
    float sail = max(min(main_, jib), abs(p.z + 0.35 * sin(up * 3.0)) - 0.03);
    return Nearer(r, float2(sail * 0.7, M_SAIL));
}

// ----- Anatolia: a fairy chimney with rooms cut into it, a hot-air balloon -----

float2 Chimney(float3 p, float radius, float height, float seed)
{
    float bound = max(length(p.xz) - radius * 1.25, max(-p.y - 3.0, p.y - height - radius));
    if (bound > 0.8)
        return float2(bound, M_TUFF);

    p.xz += radius * 0.14 * float2(sin(p.y * 0.32 + seed * 2.0), cos(p.y * 0.27 + seed));
    float rho = length(p.xz);
    float a = atan2(p.z, p.x);
    float t = saturate(p.y / height);
    // Some stand like bottles with a thin neck, others run up to a bare worn tip.
    bool hatted = Hash1(seed * 5.7) > 0.36;
    float rad = radius * (hatted ? 1.0 - 0.74 * pow(t, 0.62) + 0.05 * sin(t * 9.0 + seed) : pow(max(1.0 - t, 0.0), 0.62));
    float2 round_ = float2(cos(a), sin(a));
    float furrow = Noise3(float3(round_ * 3.4, p.y * 0.10 + seed * 7.0)) - 0.5;
    float layer = Noise2(float2(p.y * 1.7, seed + a * 0.4)) - 0.5;
    float body = rho - rad - radius * 0.34 * furrow * (1.0 - 0.6 * t) - 0.10 * layer;
    body = Smax(body, p.y - height, 0.25);

    float k = 2.0 * PI / 6.0;
    float sector = round((a + seed) / k);
    float row = round((p.y - 1.7) / 2.5);
    float pick = Hash1(sector * 3.7 + row * 11.3 + seed);
    float open_ = Rect(float2(((a + seed) - sector * k) * rad, p.y - 1.7 - row * 2.5), float2(0.30, 0.46), 0.26);
    if (pick < 0.66 || row < 0.0 || t > 0.56)
        open_ = 9.0;
    float cut = max(body, -max(open_, -body - 0.42));
    float2 r = float2(cut * 0.62, M_TUFF);
    r = Nearer(r, float2(max(body + 0.36, open_ - 0.06) * 0.62, M_WINDOW));

    // The harder stone that kept the rain off: a dark leaning hat.
    if (!hatted)
        return r;
    float3 q = p - float3(0.08 * radius, height - 0.1, 0);
    q.xy = Rot(q.xy, 0.22 * (Hash1(seed * 2.3) - 0.5) * 2.0);
    float tall = radius * (0.55 + 0.45 * Hash1(seed * 3.9));
    float hat = Smax(dot(float2(length(q.xz * float2(1.0, 1.15)), q.y - tall), normalize(float2(tall, radius * 0.50))), -q.y - 0.1, 0.45);
    hat = Smax(hat, length(q) - tall * 0.86, 0.5);
    hat += (Noise3(p * 0.9 + seed) - 0.5) * 0.75 + (Noise3(p * 2.6 + seed) - 0.5) * 0.25;
    return Nearer(r, float2(hat * 0.7, M_CAP));
}

// Its middle at the origin; radius of the widest part.
float2 Balloon(float3 p, float radius)
{
    float bound = length(p + float3(0, radius * 0.45, 0)) - radius * 1.75;
    if (bound > 1.0)
        return float2(bound, M_BALLOON);

    float a = atan2(p.z, p.x);
    float low = min(p.y, 0.0) / radius;
    float wide = 1.0 - 0.10 * low * low * low * low;
    float3 q = float3(p.x, p.y < 0.0 ? p.y / 1.46 : p.y, p.z);
    float d = length(q) - radius * wide - 0.012 * radius * abs(sin(a * 8.0));
    d = max(d * 0.72, -p.y - radius * 1.36);
    float2 r = float2(d, M_BALLOON);
    r = Nearer(r, float2(Box(p + float3(0, radius * 1.83, 0), float3(0.15, 0.115, 0.15) * radius, 0.02 * radius), M_BASKET));
    float3 c = float3(abs(p.x), p.y, abs(p.z));
    r = Nearer(r, float2(Capsule(c, float3(0.22, -1.34, 0.22) * radius, float3(0.135, -1.74, 0.135) * radius, 0.007 * radius), M_BASKET));
    return r;
}

#endif
