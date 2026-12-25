# Lanternwake - Mistwood/town.py
# Mossbarrow, the main town, planned like old Copenhagen: a canal running in from the sea with tall house rows on both sides
# (Nyhavn), a harbour front, and a cobbled square with a brick church. 38 houses, each with its own room.
# Only the layout is here. villages.py calls it and does the ground, trees and grass the same way for every village;
# paths.py decides where the streets, roads and level ground are.
from landkit import *
from lamps import *
PI = math.pi

def mossbarrow(LEVEL, PLAN, note):
    """Builds everything people made. note() tells villages.py where a home stands. Gives back the camera views."""
    CAN = PLAN["canal"]; QUAY = PLAN["quay"]; BR_ = bridge()      # canal: west, east, mouth, head
    # ---- Rows of houses ----
    KINDS = list(__import__("rooms").THEMES); order = []; pickr = random.Random(21)
    while len(order) < 60:
        k = KINDS[:]; pickr.shuffle(k)
        if order and k[0] == order[-1]: k.reverse()
        order += k
    SHOP = {"bakery", "books", "tavern", "tailor", "tearoom", "herbs", "painter", "music"}; PAPER = ["WpBlue", "WpCream", "WpGreen", "WpRose", "WpPlum", "WpOchre", "WpClay"]; COUNT = 0; last = None; wood = False
    def row(start, turn, length, tall=(2, 4), low=False):
        """Fill a street side from its left end with joined houses: every width, height and colour different from its neighbour."""
        nonlocal COUNT, last, wood
        n = max(2, round(length / 6.3)); W = [pickr.uniform(5.4, 7.6) for _ in range(n)]; W = [w * length / sum(W) for w in W]; ax = Vector((math.cos(turn), math.sin(turn), 0)); at = Vector((*start, LEVEL)); run = 0
        for i_, w in enumerate(W):
            theme = order[COUNT]; seed = 100 + COUNT; r = random.Random(seed); wall = r.choice([c for c in WALLS if c != last]); last = wall; fl = r.randint(*tall); p = at + ax * (run + w / 2); run += w; gable = fl >= 3 and r.random() < .28; timber = not gable and r.random() < .24 and not wood; wood = timber      # never two timber fronts side by side: they would share a beam
            house(p, turn, w - .02, fl, "Cream" if timber else wall, roof="Slate" if r.random() < .22 else "Tiles", bays=max(2, min(4, round(w / 2.05))), gable=gable, timber=timber, awning=theme in SHOP and r.random() < .55, dormers=r.randint(1, 2), shut=fl <= 2 and not timber and r.random() < .5 and w / max(2, min(4, round(w / 2.05))) > 2.25, tall=r.uniform(3.2, 3.45), door=r.choice(("Door", "DoorB", "Shutter")), theme=theme, paper=PAPER[(COUNT * 3 + COUNT // 7) % 7], seed=seed, swing=0 * r.random(), ends=((-1,) if i_ == 0 else ()) + ((1,) if i_ == n - 1 else ())); note(p, turn, w, 8.6); COUNT += 1
    row((-93, -334), PI / 2, 40, (3, 4)); row((-65, -294), -PI / 2, 40, (3, 4)); row((-146.5, -326.5), 0, 43, (2, 3)); row((-55, -326.5), 0, 33, (2, 3))
    row((-106, -285), PI / 2, 31); row((-52, -254), -PI / 2, 31); row((-104.5, -249.5), 0, 15.5, (2, 3)); row((-65.5, -249.5), 0, 13, (2, 3))
    print("HOMES", COUNT, "kinds", len(KINDS))

    k = M(); T_ = LEVEL + .12
    def wallbox(x0, x1, y0, y1): k.box(((x0 + x1) / 2, (y0 + y1) / 2, T_ - 3.2), (x1 - x0, y1 - y0, 6.2), "Stone"); k.box(((x0 + x1) / 2, (y0 + y1) / 2, T_), (x1 - x0 + .12, y1 - y0 + .12, .24), "Kerb")
    wallbox(CAN[0] - .8, CAN[0] + .1, QUAY, CAN[3] + .8); wallbox(CAN[1] - .1, CAN[1] + .8, QUAY, CAN[3] + .8); wallbox(CAN[0] + .1, CAN[1] - .1, CAN[3] - .1, CAN[3] + .8); wallbox(-151, CAN[0] - .8, QUAY - .5, QUAY + .5); wallbox(CAN[1] + .8, -20, QUAY - .5, QUAY + .5); wallbox(-21, -20, QUAY + .5, -317); wallbox(-151.6, -150.6, -357, QUAY - .5)
    for y in np.arange(-334, -296, 6.2): [k.tube((x, y, LEVEL + .2), (x, y, LEVEL + .8), .15, .19, "Iron", 8) for x in (CAN[0] - .4, CAN[1] + .4)]; [k.box((x, y + 3, 1.0), (.10, .6, 2.6), "OakDark") for x in (CAN[0] + .16, CAN[1] - .16)]
    for x in np.arange(-145, -23, 7.4): k.tube((x, QUAY, LEVEL + .2), (x, QUAY, LEVEL + .8), .15, .19, "Iron", 8) if not CAN[0] - 1 < x < CAN[1] + 1 else None
    k.done("QuayWalls", (0, 0, 0)); [stand(BR_, (x, y, z - 1.55), t) for x, y, z, t in PLAN["bridges"]]
    k = M(); n = 22; bx = lambda i: CAN[0] - 1.6 + (CAN[1] - CAN[0] + 3.2) * i / n; bz = lambda i: LEVEL + .10 + 1.55 * math.sin(PI * i / n)       # a humped timber footbridge over the canal
    for i in range(n): d = Vector((bx(i + 1) - bx(i), 0, bz(i + 1) - bz(i))); k.box(((bx(i) + bx(i + 1)) / 2, -301, (bz(i) + bz(i + 1)) / 2), (d.length + .02, 3.0, .14), "Oak", Matrix.Rotation(-math.atan2(d.z, d.x), 3, 'Y')); [k.box(((bx(i) + bx(i + 1)) / 2, -301 + s_ * 1.42, (bz(i) + bz(i + 1)) / 2 + z_), (d.length + .03, .12, b_), "White", Matrix.Rotation(-math.atan2(d.z, d.x), 3, 'Y')) for s_ in (1, -1) for z_, b_ in ((-.14, .34), (1.05, .10), (.6, .06))]; [k.box((bx(i), -301 + s_ * 1.42, bz(i) + .52), (.10, .10, 1.1), "White") for s_ in (1, -1)] if i % 2 == 0 else None
    k.done("Footbridge", (0, 0, 0))

    # ---- The church: brick, a copper roof gone green, and a tall stepped spire ----
    k = M(); cx, cy = -79, -249; z0 = LEVEL
    def ch(x, y, z, a, b, c, m, R=None): k.box((cx + x, cy + y, z0 + z + c / 2), (a, b, c), m, R)
    ch(0, 16, 0, 12.4, 20, 1.0, "Stone"); ch(0, 16, 1, 12, 19.6, 8.4, "ChurchBrick"); a = math.atan2(7, 6); [k.box((cx + s_ * 3.15, cy + 16, z0 + 12.9), (math.hypot(7, 6) + .5, 20.2, .24), "Patina", Matrix.Rotation(s_ * a, 3, 'Y')) for s_ in (1, -1)]; [k.face([(cx - 6, y, z0 + 9.4), (cx + 6, y, z0 + 9.4), (cx, y, z0 + 16.3)], "ChurchBrick", [(0, 0), (12, 0), (6, 7)]) for y in (cy + 6.2, cy + 25.8)]
    ch(0, 3.2, 0, 7.0, 7.0, 1.0, "Stone"); ch(0, 3.2, 1, 6.6, 6.6, 17, "ChurchBrick"); [ch(0, 3.2, z, 7.0, 7.0, .3, "White") for z in (6.6, 12.2, 17.8)]; [k.box((cx + sx * 3.2, cy + 3.2 + sy * 3.2, z0 + 9.5), (.7, .7, 17), "White") for sx in (1, -1) for sy in (1, -1)]
    r0, z = 4.6, z0 + 18.1
    for r1, up in ((3.1, 1.6), (2.7, 2.4), (3.2, .3), (1.9, 1.5), (1.6, 2.4), (2.0, .3), (.95, 1.8), (.8, 2.0), (.12, 6.5)): k.tube((cx, cy + 3.2, z), (cx, cy + 3.2, z + up), r0, r1, "Patina", 8); r0 = r1; z += up
    k.tube((cx, cy + 3.2, z - .3), (cx, cy + 3.2, z + .4), .42, .42, "Gold", 10); k.box((cx, cy + 3.2, z + 1.2), (.1, .1, 1.8), "Gold"); k.box((cx, cy + 3.2, z + 1.4), (.8, .1, .1), "Gold")
    for y_, t_ in ((-.12, 0),): k.tube((cx, cy - .10, z0 + 14.9), (cx, cy - .22, z0 + 14.9), 1.55, 1.55, "Gold", 24); k.tube((cx, cy - .16, z0 + 14.9), (cx, cy - .28, z0 + 14.9), 1.36, 1.36, "White", 24); k.box((cx, cy - .32, z0 + 15.4), (.12, .05, 1.1), "Iron"); k.box((cx + .36, cy - .32, z0 + 14.9), (.8, .05, .12), "Iron")
    def arch(x, y, z, a, b, side=False, m="Lit"):
        for g, mt, q in ((.18, "White", 0), (0, m, .05)): e = q + .06; k.box((x, y, z + b / 2), ((.12 + 2 * e, a + g * 2, b) if side else (a + g * 2, .12 + 2 * e, b)), mt); k.tube((x - .05 - e, y, z + b), (x + .05 + e, y, z + b), a / 2 + g, a / 2 + g, mt, 18) if side else (k.tube((x, y + .05 + e, z + b), (x, y - .05 - e, z + b), a / 2 + g, a / 2 + g, mt, 18), k.tube((x, y - .05 - e, z + b), (x, y + .05 + e, z + b), a / 2 + g - .006, a / 2 + g - .006, mt, 18))
    arch(cx, cy - .12, z0 + .9, 1.9, 2.5, m="Door"); arch(cx, cy - .12, z0 + 8.2, 1.3, 2.4); [arch(cx + s_ * 6.02, cy + 9.5 + i * 4.2, z0 + 3, 1.4, 3.2, True) for s_ in (1, -1) for i in range(4)]; [ch(0, -.45 - i * .36, 0, 3.4 + i * .5, .5, .9 - i * .28, "Kerb") for i in range(3)]; k.done("Church", (0, 0, 0))

    # ---- Boats, stalls, café tables, lamps ----
    for i, (x, y, t, s_) in enumerate(((-83.4, -330, .02, 0), (-74.5, -326, PI + .03, 1), (-83.5, -319.5, .03, 2), (-74.4, -315.5, .02, 5), (-83.8, -311, 0, 3), (-74.3, -306.5, PI, 4), (-83.3, -304.8, .05, 4), (-120, -341.6, PI / 2 + .05, 1), (-108, -341.4, -PI / 2, 2), (-134, -341.3, PI / 2, 3), (-44, -341.7, PI / 2, 5), (-30, -341.4, PI / 2, 0), (-58, -341.2, -PI / 2, 4), (-96, -372, .8, 5), (-40, -384, -.9, 1))): stand(B_[s_], (x, y, .02), t)
    for i, (x, y, t) in enumerate(((-96, -262, .9), (-97, -271, 1.35), (-90.5, -256.5, .3), (-62, -262, -.9), (-61, -272, -1.4), (-91, -279.5, 2.6))): stand(ST[i % 4], (x, y, LEVEL), t)
    CF = [cafe("ClothRed"), cafe("AwnA"), cafe("ClothTeal")]; LP = iron(); spots = [(-90.2, y) for y in (-329, -325.6, -316, -312.6)] + [(-67.8, y) for y in (-331, -321, -317.4, -308)] + [(-102.4, y) for y in (-279, -263)] + [(-55.7, y) for y in (-277, -266, -262.6)] + [(-112, -330.6), (-108.5, -330.4), (-36, -330.5)]
    bpy.context.view_layer.update(); hinges = [o.matrix_world.translation.copy() for o in S.objects if o.name.startswith("Door_")]; put = []
    for i, (x, y) in enumerate(spots):      # slide along the street until no front door is behind the table and no other table is close
        front = y < -329 and not -95 < x < -63; free = lambda a, b: all(abs((a - q.x) if front else (b - q.y)) > 2.5 or abs((b - q.y) if front else (a - q.x)) > 5 for q in hinges) and all(math.hypot(a - c, b - d) > 3.1 for c, d in put)
        way = next((s_ for q in range(0, 16) for s_ in (q * .3, -q * .3) if free(*((x + s_, y) if front else (x, y + s_)))), None)
        if way is None: print("CAFE no room at", x, y); continue
        x, y = (x + way, y) if front else (x, y + way); put.append((x, y)); stand(CF[i % 3], (x, y, LEVEL), i * 1.3)
    for x, y in [(-87.3, y) for y in (-333, -321.5, -309, -297.5)] + [(-70.6, y) for y in (-333, -321.5, -309, -297.5)] + [(x, -336.6) for x in (-143, -129, -115, -101, -57, -43, -29)] + [(-100, -283), (-58, -283), (-100, -254), (-59, -254), (-65.4, -238.5), (-65.4, -224), (-65.4, -209), (-107.8, -287.2)]: stand(LP, (x, y, LEVEL))
    TW = twin(); [stand(TW, (x, y, LEVEL), a) for x, y, a in ((-86, -268.5, PI / 2), (-72, -268.5, PI / 2))]
    k = M(); basin(k, -.2, .55, 2.5, 2.4, 2.2, .10, "Stone", 20); [rimstone(k, i, 20, 2.17, 2.55, .55, .68, "Kerb") for i in range(20)]; surface(k, 2.2, .56, "FountWater", 20); [k.tube((0, 0, a), (0, 0, b), r, q, m, 20) for a, b, r, q, m in ((.05, 2.0, .35, .25, "Kerb"), (2.0, 2.2, .3, 1.05, "Kerb"), (2.16, 3.0, .16, .12, "Kerb"), (3.0, 3.5, .12, .30, "Gold"))]; [rimstone(k, i, 20, .93, 1.06, 2.18, 2.31, "Kerb") for i in range(20)]; surface(k, .95, 2.27, "FountWater", 20); k.done("Fountain", (-79, -268, LEVEL))
    k = M(); [k.box((x, y, z), (a, b, c), "Kerb") for x, y, a, b in ((0, .85, 2.0, .3), (0, -.85, 2.0, .3), (.85, 0, .3, 1.4), (-.85, 0, .3, 1.4)) for z, c in ((.2, .4),)]; k.box((0, 0, .14), (1.4, 1.4, .3), "Soil" if "Soil" in MATS else "Bark"); pit = k.done("Planter")      # low stone frames for the trees on the square
    [stand(pit, (x, y, LEVEL)) for x, y in ((-86, -262), (-72, -262), (-86, -275), (-72, -275))]
    note(Vector((-79, -250, LEVEL)), 0, 12.6, 27.5)      # the church takes up room too
    return {"canal": ((-79.4, -352, 3.4), (-78.6, -292, 8.6), 24), "walk": ((-88.2, -331.4, LEVEL + 1.7), (-90.0, -296, LEVEL + 4.6), 20), "square": ((-97, -285.5, LEVEL + 1.8), (-75, -250, LEVEL + 8.5), 19), "above": ((-172, -402, 62), (-78, -285, 2), 28), "harbour": ((-44, -376, 5), (-96, -318, 9), 24)}
