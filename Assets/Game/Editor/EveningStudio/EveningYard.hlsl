// The company's own depot at dusk (the Company screen): a long hall with four docks under a canopy, the board that carries
// the company's name, an office with its lights on, a wet yard and our trucks backed up to the docks.
// Depot space: the front stands at z = 0 and looks towards -z, the first dock at x = 0, the yard at y = 0.
// _HouseAt: where the depot stands, w: which part of the truck stands there (Truck's _half), 10 more with its lamps off;
// _HouseB: how many trucks are in, the docks' spacing.

// Included twice: first the shapes, then (YARD_SURFACES) what they are made of.
#ifndef YARD_SURFACES

#define M_YARD 120
#define M_CLAD 121
#define M_ROOF 122
#define M_BOARD 123
#define M_LED 124
#define M_STRIP 125
#define M_HALL 126
#define M_CARTON 127
#define M_RACK 128
#define M_DOOR 129
#define M_BUMPER 130
#define M_NAVY 131
#define M_PLINTH 132
#define M_LAWN 133
#define M_CONE 134
#define M_TOOLS 135

#define DOCKS 4

int YardPart() { return (int)(_HouseAt.w + 0.5) % 10; }

float DockAt(float x) { return x - _HouseB.y * clamp(round(x / _HouseB.y), 0.0, DOCKS - 1.0); }

// A truck in for service (_HouseAt.w 4): cones round it, the red tool chest and a lamp on a stand. Truck space.
float2 Service(float3 t)
{
    float2 r = float2(Box(t - float3(1.0, 1.4, 1.2), float3(3.6, 1.6, 3.4), 0.0), M_CONE);
    if (r.x > 0.6)
        return r;
    r.x = 1e3;
    [loop] for (int i = 0; i < 3; i++)
    {
        float3 c = t - (i == 0 ? float3(-1.9, 0, 3.0) : i == 1 ? float3(1.0, 0, 3.6) : float3(3.4, 0, 2.6));
        float cone = max((length(c.xz) - 0.175 + 0.225 * c.y) * 0.95, max(c.y - 0.70, -c.y));
        r = Nearer(r, float2(min(cone, Box(c - float3(0, 0.025, 0), float3(0.23, 0.025, 0.23), 0.02)), M_CONE));
    }

    float3 b = t - float3(2.35, 0.0, 0.10);
    b.xz = Rot(b.xz, -0.5);
    float chest = Box(b - float3(0, 0.56, 0), float3(0.42, 0.42, 0.26), 0.03);
    chest += 0.010 * smoothstep(0.014, 0.006, abs(frac(b.y / 0.17) - 0.5) * 0.17);
    r = Nearer(r, float2(chest, M_TOOLS));
    r = Nearer(r, float2(Box(float3(abs(b.x) - 0.34, b.y - 0.07, abs(b.z) - 0.18), float3(0.03, 0.07, 0.07), 0.02), M_PLASTIC));
    r = Nearer(r, float2(Capsule(b, float3(-0.16, 1.02, 0.02), float3(0.18, 1.02, -0.06), 0.022), M_CHROME));
    return r;
}

// The trucks stand side by side: any point in the space of the truck next to it.
float3 YardTruck(float3 t)
{
    t.x += _HouseB.y * clamp(round(-t.x / _HouseB.y), 0.0, max(_HouseB.x - 1.0, 0.0));
    return t;
}

float2 Depot(float3 q)
{
    float bound = Box(q - float3(10.0, 5.6, 11.0), float3(24.0, 6.6, 14.2), 0.0);
    if (bound > 1.0)
        return float2(bound, M_CLAD);

    float dx = DockAt(q.x);
    float dock = clamp(round(q.x / _HouseB.y), 0.0, DOCKS - 1.0);
    bool shut = dock > DOCKS - 1.5;

    // --- The hall's shell: steel sheets with upright ribs over a concrete foot. ---
    float wall = Box(q - float3(10.0, 4.6, 12.0), float3(22.0, 4.6, 12.0), 0.03);
    float rib = abs(frac(q.x / 0.34) - 0.5) * 2.0;
    wall += 0.030 * smoothstep(0.35, 0.65, rib) * step(1.25, q.y) * step(q.z, 0.4);
    // The docks' openings and the lit hall behind them.
    float door = Box(float3(dx, q.y - 2.92, q.z), float3(1.36, 1.68, 1.2), 0.02);
    float room = Box(q - float3(6.0, 3.45, 5.9), float3(9.5, 2.20, 5.2), 0.0);
    wall = max(wall, -min(door, room));
    float2 r = float2(wall * 0.94, M_CLAD);
    r = Nearer(r, float2(Box(q - float3(10.0, 0.60, 11.95), float3(22.02, 0.60, 12.0), 0.02), M_PLINTH));

    // The door's rubber shelter, its bumpers and the ramp's lip; one dock's door is down.
    float frame = max(Box(float3(dx, q.y - 2.95, q.z + 0.16), float3(1.70, 2.02, 0.24), 0.05), -Box(float3(dx, q.y - 2.80, q.z), float3(1.32, 1.72, 1.2), 0.02));
    r = Nearer(r, float2(frame, M_PLASTIC));
    r = Nearer(r, float2(Box(float3(abs(dx) - 1.02, q.y - 0.86, q.z + 0.16), float3(0.17, 0.30, 0.16), 0.03), M_BUMPER));
    r = Nearer(r, float2(Box(float3(dx, q.y - 1.22, q.z + 0.10), float3(1.05, 0.035, 0.24), 0.015), M_CHROME));
    if (shut)
        r = Nearer(r, float2(Box(float3(dx, q.y - 2.92, q.z - 0.26), float3(1.42, 1.72, 0.05), 0.01) + 0.012 * smoothstep(0.07, 0.03, abs(frac(q.y / 0.56) - 0.5) * 0.56), M_DOOR));

    // Racks of cartons in the hall.
    if (q.z > 0.3 && room < 0.6)
    {
        float3 c = float3((frac(q.x / 1.36) - 0.5) * 1.36, (frac((q.y - 1.25) / 1.32) - 0.5) * 1.32, q.z - 8.6);
        float high = Hash2(floor(float2(q.x / 1.36, (q.y - 1.25) / 1.32)));
        float3 half_ = float3(0.50 + 0.10 * high, 0.34 + 0.16 * high, 0.55);
        float cartons = Box(c + float3(0.0, 0.62 - half_.y - 0.04, 0.0), half_, 0.02);
        r = Nearer(r, float2(max(cartons, q.y - 5.3) * 0.7, M_CARTON));
        float shelf = Box(float3(0.0, c.y + 0.62, c.z), float3(1.0, 0.045, 0.66), 0.01);
        float post = Box(float3(abs(c.x) - 0.68, 0.0, c.z + 0.60), float3(0.045, 9.0, 0.045), 0.01);
        r = Nearer(r, float2(max(min(shelf, post), room) * 0.8, M_RACK));
        r = Nearer(r, float2(max(q.y - 1.24, room - 0.05), M_HALL));
    }

    // --- The canopy over the docks with its strip of light. ---
    float wide = _HouseB.y * 1.5;
    r = Nearer(r, float2(Box(q - float3(wide, 5.42, -1.15), float3(wide + 2.7, 0.17, 1.45), 0.04), M_ROOF));
    r = Nearer(r, float2(Box(q - float3(wide, 5.235, -0.95), float3(wide + 2.4, 0.022, 0.09), 0.01), M_STRIP));
    float arm = abs(frac((q.x - wide) / (_HouseB.y) ) - 0.5) * _HouseB.y;
    float stay = max(Capsule(float3(arm, q.y, q.z), float3(0, 5.55, -2.35), float3(0, 6.35, -0.02), 0.035), abs(q.x - wide) - wide - 2.6);
    r = Nearer(r, float2(stay, M_POLE));

    // --- The board for the company's name: navy, a lit cyan edge, standing off the wall. ---
    float3 b = q - float3(_HouseB.z, _HouseB.w, -0.30);
    r = Nearer(r, float2(Box(b - float3(0, 0, 0.05), float3(5.92, 0.98, 0.10), 0.05), M_LED));
    r = Nearer(r, float2(Box(b, float3(5.83, 0.89, 0.14), 0.04), M_BOARD));
    r = Nearer(r, float2(Box(float3(abs(b.x) - 4.2, b.y, b.z - 0.22), float3(0.08, 0.5, 0.12), 0.01), M_STEEL));

    // --- Parapet, the thin line of light under it, things on the roof. ---
    float parapet = Box(q - float3(10.0, 9.02, 12.0), float3(22.28, 0.52, 12.28), 0.05);
    parapet += 0.010 * smoothstep(0.35, 0.65, abs(frac(q.x / 0.9) - 0.5) * 2.0) * step(q.z, 0.0);
    r = Nearer(r, float2(parapet, M_ROOF));
    r = Nearer(r, float2(Box(q - float3(10.0, 8.44, -0.06), float3(22.0, 0.035, 0.05), 0.01), M_LED));
    r = Nearer(r, float2(Box(q - float3(13.6, 10.4, 5.0), float3(1.5, 0.95, 1.2), 0.08), M_NAVY));
    r = Nearer(r, float2(Box(q - float3(-0.8, 10.2, 4.0), float3(1.1, 0.8, 1.0), 0.08), M_NAVY));
    r = Nearer(r, float2(CylinderY(q - float3(3.4, 10.6, 3.6), 0.34, 1.1, 0.04), M_CHROME));
    r = Nearer(r, float2(CylinderY(q - float3(4.5, 10.4, 3.6), 0.34, 0.9, 0.04), M_CHROME));

    // --- The office at the near end: dark sheets, two floors of windows, the door under its own little roof. ---
    float3 o = q - float3(-8.3, 0.0, 0.0);
    float office = Box(o - float3(0, 4.55, 5.0), float3(4.3, 4.55, 6.1), 0.04);
    float2 w = float2(abs(frac(o.x / 1.95 + 0.5) - 0.5) * 1.95, o.y < 4.5 ? o.y - 2.45 : o.y - 6.45);
    float pane = max(Rect(w, float2(0.80, 0.86), 0.04), abs(o.x) - 3.85);
    if (o.y < 4.5)
        pane = max(pane, o.x - 1.70);
    office = max(office, -max(pane, o.z + 0.98));
    r = Nearer(r, float2(office, M_NAVY));
    float glass = max(pane, abs(o.z + 0.99) - 0.02);
    r = Nearer(r, float2(glass, M_WINDOW));
    // The door at its far end, under a small roof.
    float entrance = Box(o - float3(2.93, 1.30, -1.06), float3(0.92, 1.32, 0.10), 0.02);
    r.x = max(r.x, -Box(o - float3(2.93, 1.28, -1.2), float3(0.80, 1.22, 0.30), 0.01));
    r = Nearer(r, float2(max(entrance, -Box(o - float3(2.93, 1.28, -1.2), float3(0.80, 1.22, 0.60), 0.01)), M_STEEL));
    r = Nearer(r, float2(Box(o - float3(2.93, 1.28, -0.98), float3(0.80, 1.22, 0.02), 0.0), M_WINDOW));
    r = Nearer(r, float2(Box(o - float3(2.93, 1.28, -1.04), float3(0.03, 1.22, 0.04), 0.0), M_STEEL));
    r = Nearer(r, float2(Box(o - float3(2.93, 2.92, -1.75), float3(1.35, 0.07, 0.72), 0.03), M_ROOF));
    float bars = max(min(abs(w.x) - 0.028, abs(w.y - 0.30) - 0.028), max(pane, abs(o.z + 1.04) - 0.045));
    r = Nearer(r, float2(bars, M_STEEL));
    r = Nearer(r, float2(Box(o - float3(0, 9.20, 5.0), float3(4.42, 0.20, 6.22), 0.03), M_ROOF));
    r = Nearer(r, float2(Box(o - float3(0, 8.93, -1.16), float3(4.3, 0.030, 0.04), 0.01), M_LED));
    return r;
}

float2 YardAt(float3 p)
{
    float2 r = float2(p.y, M_YARD);
    float3 q = p - _HouseAt.xyz;
    // A kerb and a lawn at the office's side.
    r = Nearer(r, float2(Box(q - float3(-33.4, 0.02, 0.0), float3(20.0, 0.15, 60.0), 0.05), M_LAWN));
    r = Nearer(r, Depot(q));

    if (_HouseB.x > 0.5)
    {
        float3 t = p - _TruckAt.xyz;
        t.xz = Rot(t.xz, _TruckAt.w);
        _half = YardPart();
        r = Nearer(r, Truck(YardTruck(t)));
        if (_half == 4)
            r = Nearer(r, Service(t));
    }

    [loop] for (int k = 0; k < _Posts; k++)
    {
        float3 m = p - _Post[k].xyz;
        float reach = max(length(m.xz) - 2.8, abs(m.y - 4.8) - 5.4);
        if (reach > 0.6) { r = Nearer(r, float2(reach, M_POLE)); continue; }
        m.xz = Rot(m.xz, _Post[k].w);
        float pole = Capsule(m, float3(0, 0, 0), float3(0, 9.4, 0), 0.105 - 0.005 * m.y);
        pole = min(pole, Capsule(float3(m.x, m.y, abs(m.z)), float3(0, 9.35, 0), float3(0, 9.55, 0.95), 0.05));
        r = Nearer(r, float2(pole, M_POLE));
        float3 head = float3(m.x, m.y - 9.55, abs(m.z) - 1.25);
        r = Nearer(r, float2(Box(head, float3(0.15, 0.06, 0.40), 0.04), M_POLE));
        r = Nearer(r, float2(Box(head + float3(0, 0.07, 0), float3(0.11, 0.02, 0.33), 0.015), M_LAMP));
    }

    [loop] for (int i = 0; i < _Plants; i++)
    {
        float2 v = PlantOf(i, p);
        if (v.x < r.x) { r = v; _plant = i; }
    }

    return r;
}
#else

bool YardSurface(float3 p, float3 n, int id, inout Surface s)
{
    float3 q = p - _HouseAt.xyz;
    if (id == M_YARD)
    {
        float fine = Noise2(p.xz * 5.0);
        float worn = Fbm2(p.xz * float2(0.30, 0.16), 4);
        float3 tar = float3(0.066, 0.070, 0.082) * (0.55 + 0.9 * worn) * (0.86 + 0.28 * fine);
        // Concrete slabs right before the docks.
        float slab = smoothstep(-15.6, -15.4, q.z) * step(-3.0, q.x) * step(q.x, _HouseB.y * 3.0 + 3.0);
        float3 stone = float3(0.170, 0.172, 0.180) * (0.62 + 0.62 * worn) * (0.90 + 0.2 * fine);
        float2 joint = abs(frac(float2(q.x / 4.0 + 0.5, q.z / 5.0)) - 0.5) * float2(4.0, 5.0);
        stone *= 1.0 - 0.45 * smoothstep(0.05, 0.015, 2.0 - joint.x) - 0.40 * smoothstep(0.05, 0.015, 2.5 - joint.y);
        s.albedo = lerp(tar, stone, slab);
        // Bay lines between the docks, a yellow line where the lane begins.
        float chips = smoothstep(0.26, 0.40, Fbm2(p.xz * 4.0, 3));
        float bay = abs(frac(q.x / _HouseB.y) - 0.5) * _HouseB.y;
        float white_ = step(bay, 0.075) * step(-15.0, q.z) * step(q.z, -0.8) * step(-2.6, q.x) * step(q.x, _HouseB.y * 3.0 + 2.6);
        float gold = step(abs(q.z + 16.6), 0.085) * step(-13.0, q.x) + step(abs(q.z + 23.2), 0.085) * step(-13.0, q.x) * step(frac(q.x / 5.0), 0.55);
        s.albedo = lerp(s.albedo, float3(0.52, 0.52, 0.50), white_ * chips * 0.9);
        s.albedo = lerp(s.albedo, float3(0.52, 0.31, 0.035), saturate(gold) * chips * 0.9);
        // It rained this afternoon.
        float wet = smoothstep(0.42, 0.62, Fbm2(p.xz * float2(0.24, 0.17) + 7.0, 4));
        s.rough = lerp(0.62, 0.11, wet);
        s.albedo *= lerp(1.0, 0.62, wet);
        return true;
    }

    if (_HouseAt.w > 9.5 && (id == M_HEADLAMP || id == M_AMBER || id == M_TAIL))
    {
        s.albedo = id == M_HEADLAMP ? 0.55 : id == M_AMBER ? float3(0.45, 0.17, 0.02) : float3(0.30, 0.02, 0.012);
        s.rough = 0.12;
        s.f0 = 0.08;
        return true;
    }

    if (id == M_CONE)
    {
        float up = p.y;
        s.albedo = abs(up - 0.40) < 0.075 ? 0.62 : up < 0.05 ? float3(0.030, 0.030, 0.032) : float3(0.62, 0.135, 0.018);
        s.rough = 0.55;
        return true;
    }

    if (id == M_TOOLS) { s.albedo = p.y > 0.95 ? 0.03 : float3(0.36, 0.030, 0.022); s.rough = 0.3; return true; }

    if (id == M_LAWN)
    {
        float fine = Noise2(p.xz * 6.0);
        bool kerb = q.x > -13.75;
        s.albedo = kerb ? float3(0.20, 0.20, 0.21) * (0.8 + 0.3 * fine) : lerp(float3(0.026, 0.056, 0.026), float3(0.070, 0.105, 0.036), Fbm2(p.xz * 0.3, 3)) * (0.6 + 0.8 * fine);
        s.leaf = kerb ? 0.0 : 0.3;
        return true;
    }

    if (id == M_CLAD)
    {
        s.albedo = float3(0.330, 0.350, 0.395) * (0.80 + 0.26 * Noise3(q * float3(0.8, 0.25, 0.8)));
        // Sheets meet every few metres; rain has run down them.
        float seam = abs(frac(q.x / 6.12) - 0.5) * 6.12;
        s.albedo *= 1.0 - 0.45 * smoothstep(0.05, 0.02, 3.06 - seam);
        s.albedo *= lerp(1.0, 0.80, smoothstep(0.55, 0.9, Noise3(float3(q.x * 3.0, q.y * 0.25, 1.0))));
        s.albedo = lerp(s.albedo, float3(0.13, 0.12, 0.115), 0.45 * smoothstep(2.2, 1.2, q.y + 0.6 * Noise2(q.xy)));
        s.rough = 0.42;
        s.f0 = 0.06;
        if (q.z > 0.35)
        {
            s.albedo = float3(0.46, 0.43, 0.38);
            s.rough = 0.9;
        }

        return true;
    }

    if (id == M_PLINTH) { s.albedo = float3(0.150, 0.150, 0.158) * (0.6 + 0.7 * Fbm2(q.xy * float2(0.8, 1.6), 4)); s.rough = 0.85; return true; }
    if (id == M_ROOF) { s.albedo = float3(0.022, 0.085, 0.215) * (0.80 + 0.35 * Noise3(q * float3(0.7, 2.0, 0.7))); s.rough = 0.34; s.f0 = 0.06; return true; }
    if (id == M_NAVY) { s.albedo = float3(0.034, 0.052, 0.092) * (0.75 + 0.45 * Noise3(q * float3(1.0, 0.4, 1.0))); s.rough = 0.40; s.f0 = 0.05; return true; }
    if (id == M_BOARD) { s.albedo = float3(0.010, 0.024, 0.056); s.rough = 0.5; s.emit = float3(0.010, 0.030, 0.066) * (0.55 + 0.45 * smoothstep(-0.9, 0.9, q.y - _HouseB.w)); return true; }
    if (id == M_LED) { s.albedo = float3(0.02, 0.30, 0.42); s.emit = float3(0.06, 1.05, 1.55); return true; }
    if (id == M_STRIP) { s.albedo = 0.5; s.emit = float3(9.0, 6.4, 3.6); return true; }
    if (id == M_HALL) { s.albedo = float3(0.25, 0.24, 0.23) * (0.8 + 0.4 * Noise2(q.xz)); s.rough = 0.35; return true; }
    if (id == M_CARTON)
    {
        float pick = Hash2(floor(float2(q.x / 1.36, (q.y - 1.25) / 1.32)) + 3.0);
        s.albedo = lerp(float3(0.36, 0.205, 0.095), float3(0.52, 0.335, 0.175), pick) * (0.85 + 0.3 * Noise3(q * 3.0));
        if (pick > 0.80) s.albedo = float3(0.030, 0.20, 0.30);
        s.rough = 0.85;
        return true;
    }

    if (id == M_RACK) { s.albedo = float3(0.42, 0.120, 0.020); s.rough = 0.5; return true; }
    if (id == M_DOOR) { s.albedo = float3(0.42, 0.44, 0.48) * (0.85 + 0.25 * Noise3(q * float3(0.7, 2.0, 0.7))); s.rough = 0.4; return true; }
    if (id == M_BUMPER) { s.albedo = float3(0.50, 0.295, 0.025); s.rough = 0.6; return true; }
    if (id == M_WINDOW)
    {
        // Someone still works upstairs; a few rooms are dark.
        float3 o = q - float3(-8.3, 0.0, 0.0);
        float room = Hash2(float2(floor(o.x / 1.95 + 0.5), o.y < 4.5 ? 0.0 : 1.0) + 4.0);
        s.albedo = 0.03;
        s.rough = 0.08;
        s.f0 = 0.06;
        // A blind half down, a plant on the sill, shelves along the back wall.
        float2 in_ = float2(frac(o.x / 1.95 + 0.5) - 0.5, o.y < 4.5 ? o.y - 2.45 : o.y - 6.45);
        float blind = step(1.0 - 1.6 * Hash2(float2(room, 3.0)), in_.y + 0.86) * (0.70 + 0.30 * step(0.5, frac(o.y * 7.0)));
        float shelf = step(0.72, Noise2(float2(o.x * 5.0, floor(o.y * 3.2) * 3.0))) * step(in_.y, 0.25);
        float leafy = smoothstep(0.05, -0.05, length((in_ - float2(0.18, -0.62)) * float2(2.4, 1.0)) - 0.20 - 0.10 * Noise2(o.xy * 9.0)) * step(0.55, room);
        float3 lit = lerp(float3(1.55, 0.80, 0.31), float3(2.35, 1.45, 0.70), room) * (0.60 + 0.40 * Noise3(q * float3(1.3, 0.9, 1.0) + 2.0));
        lit *= lerp(1.0, 0.62, blind) * (1.0 - 0.45 * shelf) * (1.0 - 0.80 * leafy);
        s.emit = room < 0.22 ? float3(0.05, 0.07, 0.11) : lit;
        return true;
    }

    return false;
}
#endif
