"""Geometric quadruped skeletal animation synthesizer for Tripo Studio beasts.

Classifies limb chains, spine, head, and tail purely by 3D anatomical geometry
(position along forward/right/up axes and ground reach) so it stays reliable
even when Tripo v2.5 assigns scrambled bone names.
"""

import math
from mathutils import Vector

from anim_utils import (
    add_rot,
    create_procedural_action,
    find_root_bone,
    mark,
    smoothstep,
    walk_chain,
    world_delta_to_bone_loc,
    world_head,
    world_tail,
)


def detect_quadruped_forward(rig, mins: Vector, maxs: Vector) -> Vector:
    """Detect quadruped forward vector (+head - rear) in XY plane."""
    # Prefer longest horizontal axis; disambiguate head end by highest bone Z (head/crest sits higher than tail)
    # or by explicitly named Head vs Tail if reliable.
    size_x = maxs.x - mins.x
    size_y = maxs.y - mins.y
    axis = Vector((1.0, 0.0, 0.0)) if size_x >= size_y else Vector((0.0, 1.0, 0.0))
    center = (mins + maxs) * 0.5

    # Compare average height of upper bones in +axis half vs -axis half (head/shoulders are higher than rump/tail)
    pos_z = []
    neg_z = []
    for b in rig.pose.bones:
        p = world_head(rig, b)
        proj = (p - center).dot(axis)
        if proj > 0.08 * max(size_x, size_y):
            pos_z.append(p.z)
        elif proj < -0.08 * max(size_x, size_y):
            neg_z.append(p.z)

    if pos_z and neg_z:
        pos_top = sorted(pos_z)[-max(1, len(pos_z) // 3):]
        neg_top = sorted(neg_z)[-max(1, len(neg_z) // 3):]
        if sum(pos_top) / len(pos_top) >= sum(neg_top) / len(neg_top):
            return axis
        return -axis
    return axis


def classify_quadruped_bones(rig, fwd: Vector, mins: Vector, maxs: Vector):
    """Identify FL/FR/HL/HR leg chains, spine, head, and tail strictly by 3D geometry."""
    up = Vector((0.0, 0.0, 1.0))
    right = fwd.cross(up).normalized()
    root = find_root_bone(rig)
    center = (mins + maxs) * 0.5
    body_len = max(0.2, abs((maxs - mins).dot(fwd)))
    body_width = max(0.15, abs((maxs - mins).dot(right)))
    body_height = max(0.2, maxs.z - mins.z)
    ground_z = mins.z

    # Find every candidate downward leg chain: starts off-center laterally and reaches near the ground.
    leg_chains = []
    for b in rig.pose.bones:
        if b == root:
            continue
        ph = world_head(rig, b)
        lat = abs((ph - center).dot(right))
        # Must branch off a midline parent (or pelvis/spine) into a lateral leg root
        if b.parent is None:
            continue
        parent_lat = abs((world_head(rig, b.parent) - center).dot(right))
        if lat < body_width * 0.14 or parent_lat >= lat * 0.85:
            continue
        chain = walk_chain(b)
        if len(chain) < 2:
            continue
        lowest_z = min(world_tail(rig, c).z for c in chain)
        if lowest_z > ground_z + body_height * 0.30:
            continue
        # Ensure it's a leg going downward, not a tusk/horn going upward
        if world_head(rig, chain[0]).z - lowest_z < body_height * 0.22:
            continue
        leg_chains.append(chain)

    # Deduplicate overlapping sub-chains (keep highest-starting chain for each tip)
    tip_best = {}
    for ch in leg_chains:
        tip = ch[-1].name
        if tip not in tip_best or len(ch) > len(tip_best[tip]):
            tip_best[tip] = ch
    unique_chains = list(tip_best.values())

    def pick_quadrant(want_front: bool, want_right: bool):
        scored = []
        for ch in unique_chains:
            p = world_head(rig, ch[0]) - center
            f_val = p.dot(fwd)
            r_val = p.dot(right)
            if (f_val >= -body_len * 0.08 if want_front else f_val <= body_len * 0.08) and (
                r_val >= 0 if want_right else r_val <= 0
            ):
                score = (f_val if want_front else -f_val) + 0.5 * (r_val if want_right else -r_val)
                scored.append((score, ch))
        if not scored:
            return []
        scored.sort(key=lambda x: x[0], reverse=True)
        return scored[0][1]

    fl_chain = pick_quadrant(True, False)
    fr_chain = pick_quadrant(True, True)
    hl_chain = pick_quadrant(False, False)
    hr_chain = pick_quadrant(False, True)

    limb_set = set(fl_chain + fr_chain + hl_chain + hr_chain)

    # Midline bones (not in legs, not root) split into tail (behind hind hips), spine (torso), head (front)
    mid_bones = [
        b for b in rig.pose.bones
        if b != root and b not in limb_set and abs((world_head(rig, b) - center).dot(right)) < body_width * 0.24
    ]

    hind_f = min(
        [world_head(rig, ch[0]).dot(fwd) for ch in (hl_chain, hr_chain) if ch] or [center.dot(fwd) - body_len * 0.2]
    )
    front_f = max(
        [world_head(rig, ch[0]).dot(fwd) for ch in (fl_chain, fr_chain) if ch] or [center.dot(fwd) + body_len * 0.2]
    )

    tail = sorted(
        [b for b in mid_bones if world_head(rig, b).dot(fwd) < hind_f - body_len * 0.04],
        key=lambda b: -world_head(rig, b).dot(fwd),
    )
    head = sorted(
        [b for b in mid_bones if world_head(rig, b).dot(fwd) > front_f + body_len * 0.04],
        key=lambda b: world_head(rig, b).dot(fwd),
    )
    tail_set = set(tail)
    head_set = set(head)
    spine = sorted(
        [b for b in mid_bones if b not in tail_set and b not in head_set and world_head(rig, b).z < maxs.z - body_height * 0.12],
        key=lambda b: world_head(rig, b).dot(fwd),
    )

    def map_front(chain):
        if len(chain) >= 4:
            return {"shoulder": chain[0], "upper": chain[1], "lower": chain[2], "paw": chain[3]}
        if len(chain) == 3:
            return {"shoulder": None, "upper": chain[0], "lower": chain[1], "paw": chain[2]}
        if len(chain) == 2:
            return {"shoulder": None, "upper": chain[0], "lower": chain[1], "paw": None}
        return {"shoulder": None, "upper": None, "lower": None, "paw": None}

    def map_hind(chain):
        if len(chain) >= 4:
            return {"thigh": chain[0], "shin": chain[1], "hock": chain[2], "paw": chain[3]}
        if len(chain) == 3:
            return {"thigh": chain[0], "shin": chain[1], "hock": chain[2], "paw": None}
        if len(chain) == 2:
            return {"thigh": chain[0], "shin": chain[1], "hock": None, "paw": None}
        return {"thigh": None, "shin": None, "hock": None, "paw": None}

    print(
        "[anim_quadruped] Detected chains:",
        "\n  FL:", [b.name for b in fl_chain],
        "\n  FR:", [b.name for b in fr_chain],
        "\n  HL:", [b.name for b in hl_chain],
        "\n  HR:", [b.name for b in hr_chain],
        "\n  Spine:", [b.name for b in spine[:5]],
        "Head:", [b.name for b in head[:4]],
        "Tail:", [b.name for b in tail[:4]],
    )

    return {
        "root": root,
        "fwd": fwd,
        "right": right,
        "up": up,
        "spine": spine[:4],
        "head": head[:3],
        "tail": tail,
        "fl": map_front(fl_chain),
        "fr": map_front(fr_chain),
        "hl": map_hind(hl_chain),
        "hr": map_hind(hr_chain),
    }


def synthesize_quadruped_clips(rig, existing_names: set, fwd: Vector, mins: Vector, maxs: Vector, species: str):
    """Synthesize clean, anatomically grounded skeletal clips on a Tripo quadruped rig.

    Sign convention (Rodrigues for right = fwd x up):
      +angle around `right` pitches trunk nose UP, and swings a downward limb FORWARD (+fwd).
      -angle around `right` pitches trunk nose DOWN, and swings a downward limb BACKWARD (-fwd).
    """
    rest_height = max(0.01, maxs.z - mins.z)
    g = classify_quadruped_bones(rig, fwd, mins, maxs)
    root = g["root"]
    right = g["right"]
    up = g["up"]
    created = []

    all_limb_bones = [
        b for leg in (g["fl"], g["fr"], g["hl"], g["hr"]) for b in leg.values() if b is not None
    ]

    # Species-tuned gait parameters
    is_heavy = species in ("elephant", "bear", "ox", "boar")
    is_low_reptile = species in ("crocodile", "lizard", "pangolin")
    stride_walk = 0.24 if is_heavy else 0.28 if is_low_reptile else 0.34
    lift_walk = 0.34 if is_heavy else 0.38 if is_low_reptile else 0.46

    def pose_front_leg_cycle(leg, phase, stride_amp, lift_amp, stance_frac=0.62):
        p = phase % 1.0
        if p < stance_frac:
            t = p / stance_frac
            swing = (1.0 - 2.0 * t) * stride_amp
            elbow = -0.09 * math.sin(t * math.pi)
            paw = -swing * 0.40
            shoulder = swing * 0.22
        else:
            s = (p - stance_frac) / (1.0 - stance_frac)
            ease = smoothstep(0.0, 1.0, s)
            lift = math.sin(s * math.pi)
            swing = (-1.0 + 2.0 * ease) * stride_amp
            elbow = -lift_amp * lift * (1.0 - 0.35 * s)
            paw = -0.32 * lift - swing * 0.22
            shoulder = swing * 0.22 + 0.06 * lift
        add_rot(rig, leg["shoulder"], right, shoulder)
        add_rot(rig, leg["upper"], right, swing)
        add_rot(rig, leg["lower"], right, elbow)
        add_rot(rig, leg["paw"], right, paw)

    def pose_hind_leg_cycle(leg, phase, stride_amp, lift_amp, stance_frac=0.62):
        p = phase % 1.0
        if p < stance_frac:
            t = p / stance_frac
            swing = (1.0 - 2.0 * t) * stride_amp
            shin = -0.07 * math.sin(t * math.pi)
            hock = 0.07 * math.sin(t * math.pi) - 0.10 * smoothstep(0.65, 1.0, t)
            paw = -swing * 0.32
        else:
            s = (p - stance_frac) / (1.0 - stance_frac)
            ease = smoothstep(0.0, 1.0, s)
            lift = math.sin(s * math.pi)
            swing = (-1.0 + 2.0 * ease) * stride_amp + 0.12 * lift
            shin = -lift_amp * lift
            hock = (lift_amp * 0.68) * lift
            paw = -0.22 * lift
        add_rot(rig, leg["thigh"], right, swing)
        add_rot(rig, leg["shin"], right, shin)
        add_rot(rig, leg["hock"], right, hock)
        add_rot(rig, leg["paw"], right, paw)

    # 1. IDLE
    if "idle" not in existing_names:
        def idle_pose(u):
            tau = math.tau * u
            breath = math.sin(tau)
            sway = math.sin(tau * 0.5)
            root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, breath * rest_height * 0.012)))
            add_rot(rig, root, right, breath * 0.020)
            for i, b in enumerate(g["spine"]):
                add_rot(rig, b, right, -breath * 0.018 * (1.0 - 0.15 * i))
                add_rot(rig, b, up, sway * 0.018)
            for i, b in enumerate(g["head"]):
                add_rot(rig, b, right, breath * 0.040)
                add_rot(rig, b, up, math.sin(tau + 0.6) * 0.08 if i == 0 else 0.0)
            for i, b in enumerate(g["tail"]):
                add_rot(rig, b, up, math.sin(tau - i * 0.45) * 0.13)
                add_rot(rig, b, right, math.cos(tau - i * 0.45) * 0.04)
            return [(root, True)] + mark(g["spine"] + g["head"] + g["tail"])

        created.append(create_procedural_action(rig, "idle", 72, idle_pose))

    # 2. WALK (36 frames @ 30fps = 1.2s)
    if "walk" not in existing_names:
        def walk_pose(u):
            tau = math.tau * u
            pose_hind_leg_cycle(g["hl"], u + 0.00, stride_amp=stride_walk, lift_amp=lift_walk, stance_frac=0.62)
            pose_front_leg_cycle(g["fl"], u + 0.25, stride_amp=stride_walk, lift_amp=lift_walk, stance_frac=0.62)
            pose_hind_leg_cycle(g["hr"], u + 0.50, stride_amp=stride_walk, lift_amp=lift_walk, stance_frac=0.62)
            pose_front_leg_cycle(g["fr"], u + 0.75, stride_amp=stride_walk, lift_amp=lift_walk, stance_frac=0.62)

            bob = -math.cos(tau * 2.0) * rest_height * (0.014 if is_heavy else 0.020)
            lat = math.sin(tau) * rest_height * (0.024 if is_low_reptile else 0.016)
            root.location = world_delta_to_bone_loc(rig, root, right * lat + Vector((0.0, 0.0, bob)))
            add_rot(rig, root, right, math.sin(tau * 2.0) * 0.028)
            add_rot(rig, root, fwd, math.sin(tau) * (0.055 if is_low_reptile else 0.035))

            for i, b in enumerate(g["spine"]):
                add_rot(rig, b, up, math.sin(tau - i * 0.5) * (0.095 if is_low_reptile else 0.042))
            for i, b in enumerate(g["head"]):
                add_rot(rig, b, right, -math.sin(tau * 2.0) * 0.032 if i == 0 else 0.0)
                add_rot(rig, b, up, -math.sin(tau) * 0.042 if i == 0 else 0.0)
            for i, b in enumerate(g["tail"]):
                add_rot(rig, b, up, math.sin(tau - i * 0.45) * (0.20 if is_low_reptile else 0.13))
            return [(root, True)] + mark(g["spine"] + g["head"] + g["tail"] + all_limb_bones)

        created.append(create_procedural_action(rig, "walk", 36, walk_pose))

    # 3. RUN (20 frames @ 30fps = 0.67s)
    if "run" not in existing_names:
        def run_pose(u):
            tau = math.tau * u
            s_amp = 0.40 if is_heavy else 0.54
            l_amp = 0.48 if is_heavy else 0.64
            pose_front_leg_cycle(g["fl"], u + 0.00, stride_amp=s_amp, lift_amp=l_amp, stance_frac=0.46)
            pose_front_leg_cycle(g["fr"], u + 0.14, stride_amp=s_amp, lift_amp=l_amp, stance_frac=0.46)
            pose_hind_leg_cycle(g["hl"], u + 0.50, stride_amp=s_amp, lift_amp=l_amp, stance_frac=0.46)
            pose_hind_leg_cycle(g["hr"], u + 0.64, stride_amp=s_amp, lift_amp=l_amp, stance_frac=0.46)

            bound_z = math.sin(tau) * rest_height * (0.032 if is_heavy else 0.052)
            root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, bound_z)))
            add_rot(rig, root, right, math.cos(tau) * (0.07 if is_heavy else 0.12))
            for i, b in enumerate(g["spine"]):
                add_rot(rig, b, right, -math.cos(tau - i * 0.25) * (0.04 if is_heavy else 0.07))
            for i, b in enumerate(g["head"]):
                add_rot(rig, b, right, -math.cos(tau) * 0.08 if i == 0 else 0.0)
            for i, b in enumerate(g["tail"]):
                add_rot(rig, b, right, -math.sin(tau - i * 0.3) * 0.08)
            return [(root, True)] + mark(g["spine"] + g["head"] + g["tail"] + all_limb_bones)

        created.append(create_procedural_action(rig, "run", 20, run_pose))

    # 4. WINDUP (24 frames = 0.8s — species-flavored!)
    if "windup" not in existing_names:
        def windup_pose(u):
            w = smoothstep(0.0, 0.78, u)
            tremor = math.sin(u * math.tau * 3.0) * 0.015 * w
            if species in ("boar", "ox"):
                # Lower head & paw ground with front hoof before charging!
                paw = math.sin(u * math.tau * 2.0) * w
                root.location = world_delta_to_bone_loc(
                    rig, root, (-fwd * rest_height * 0.08 + Vector((0.0, 0.0, -rest_height * 0.06))) * w
                )
                add_rot(rig, root, right, -0.16 * w + tremor)
                for i, b in enumerate(g["head"]):
                    add_rot(rig, b, right, -0.32 * w if i == 0 else -0.10 * w)
                add_rot(rig, g["fr"]["upper"], right, 0.28 * paw)
                add_rot(rig, g["fr"]["lower"], right, -0.45 * max(0.0, paw))
            elif species in ("elephant", "bear"):
                # Rear front body/leg up to stomp or slam!
                root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, rest_height * 0.08 * w)))
                add_rot(rig, root, right, (0.45 if species == "bear" else 0.24) * w + tremor)
                for leg in (g["fl"], g["fr"]):
                    add_rot(rig, leg["upper"], right, (0.75 if species == "bear" else 0.55) * w)
                    add_rot(rig, leg["lower"], right, -0.45 * w)
                for i, b in enumerate(g["head"]):
                    add_rot(rig, b, right, 0.18 * w if i == 0 else 0.0)
            elif species == "crocodile":
                # Coil tail to the side before sweeping!
                root.location = world_delta_to_bone_loc(rig, root, Vector((0.0, 0.0, -rest_height * 0.06 * w)))
                add_rot(rig, root, up, -0.35 * w)
                for b in g["spine"]:
                    add_rot(rig, b, up, -0.14 * w)
                for b in g["tail"]:
                    add_rot(rig, b, up, -0.26 * w)
            else:
                # Predator crouch & coil (tiger/wolf/lion/deer/lizard/pangolin)
                root.location = world_delta_to_bone_loc(
                    rig, root, (-fwd * rest_height * 0.13 + Vector((0.0, 0.0, -rest_height * 0.11))) * w
                )
                add_rot(rig, root, right, -0.14 * w + tremor)
                for i, b in enumerate(g["spine"]):
                    add_rot(rig, b, right, (0.08 if i < 2 else -0.06) * w)
                for i, b in enumerate(g["head"]):
                    add_rot(rig, b, right, (0.26 if i == 0 else -0.06) * w)
                for leg in (g["fl"], g["fr"]):
                    add_rot(rig, leg["upper"], right, -0.26 * w)
                    add_rot(rig, leg["lower"], right, 0.44 * w)
                for leg in (g["hl"], g["hr"]):
                    add_rot(rig, leg["thigh"], right, 0.28 * w)
                    add_rot(rig, leg["shin"], right, -0.42 * w)
                for i, b in enumerate(g["tail"]):
                    add_rot(rig, b, up, math.sin(u * math.tau * 2.0 - i * 0.4) * 0.16 * w)
            return [(root, True)] + mark(g["spine"] + g["head"] + g["tail"] + all_limb_bones)

        created.append(create_procedural_action(rig, "windup", 24, windup_pose))

    # 5. STRIKE (18 frames = 0.6s — species-flavored!)
    if "strike" not in existing_names:
        def strike_pose(u):
            leap = math.sin(min(1.0, u / 0.88) * math.pi)
            slash = smoothstep(0.12, 0.50, u) * (1.0 - smoothstep(0.58, 1.0, u))
            if species in ("boar", "ox"):
                # Explosive upward tusk/horn gore while charging forward!
                gore = smoothstep(0.15, 0.55, u) * (1.0 - smoothstep(0.65, 1.0, u))
                root.location = world_delta_to_bone_loc(rig, root, fwd * rest_height * 0.22 * leap)
                add_rot(rig, root, right, -0.10 * leap + 0.22 * gore)
                for i, b in enumerate(g["head"]):
                    add_rot(rig, b, right, -0.25 * (1.0 - gore) * leap + 0.52 * gore if i == 0 else 0.14 * gore)
                pose_front_leg_cycle(g["fl"], u * 1.4, 0.42, 0.50, 0.5)
                pose_front_leg_cycle(g["fr"], u * 1.4 + 0.5, 0.42, 0.50, 0.5)
                pose_hind_leg_cycle(g["hl"], u * 1.4 + 0.5, 0.42, 0.50, 0.5)
                pose_hind_leg_cycle(g["hr"], u * 1.4, 0.42, 0.50, 0.5)
            elif species in ("elephant", "bear"):
                # Heavy downward slam from rear-up!
                slam = smoothstep(0.0, 0.48, u)
                impact = math.sin(smoothstep(0.35, 0.85, u) * math.pi)
                up_hold = 1.0 - slam
                root.location = world_delta_to_bone_loc(
                    rig, root, (fwd * rest_height * 0.14 * slam + Vector((0.0, 0.0, rest_height * (0.08 * up_hold - 0.10 * impact))))
                )
                add_rot(rig, root, right, (0.38 * up_hold - 0.22 * impact))
                for leg in (g["fl"], g["fr"]):
                    add_rot(rig, leg["upper"], right, 0.65 * up_hold - 0.18 * impact)
                    add_rot(rig, leg["lower"], right, -0.40 * up_hold + 0.20 * impact)
            elif species == "crocodile":
                # Whip tail & body around in a 140-degree sweep!
                sweep = -0.35 + 1.35 * smoothstep(0.05, 0.65, u) * (1.0 - 0.65 * smoothstep(0.72, 1.0, u))
                add_rot(rig, root, up, sweep * 0.55)
                for b in g["spine"]:
                    add_rot(rig, b, up, sweep * 0.18)
                for b in g["tail"]:
                    add_rot(rig, b, up, sweep * 0.34)
            else:
                # Pounce & double-claw/fang lunge
                root.location = world_delta_to_bone_loc(
                    rig, root, (fwd * rest_height * 0.22 + Vector((0.0, 0.0, rest_height * 0.12))) * leap
                )
                add_rot(rig, root, right, 0.28 * leap)
                for i, b in enumerate(g["spine"]):
                    add_rot(rig, b, right, (0.08 if i < 2 else -0.06) * leap)
                    add_rot(rig, b, up, 0.12 * slash)
                for i, b in enumerate(g["head"]):
                    add_rot(rig, b, right, -0.16 * leap)
                add_rot(rig, g["fl"]["upper"], right, 0.78 * leap - 0.28 * slash)
                add_rot(rig, g["fl"]["upper"], fwd, -0.20 * slash)
                add_rot(rig, g["fl"]["lower"], right, -0.32 * leap + 0.22 * slash)
                add_rot(rig, g["fr"]["upper"], right, 0.90 * leap - 0.16 * slash)
                add_rot(rig, g["fr"]["upper"], fwd, 0.20 * slash)
                add_rot(rig, g["fr"]["lower"], right, -0.32 * leap + 0.22 * slash)
                for leg in (g["hl"], g["hr"]):
                    add_rot(rig, leg["thigh"], right, -0.42 * leap)
                    add_rot(rig, leg["shin"], right, 0.20 * leap)
                for i, b in enumerate(g["tail"]):
                    add_rot(rig, b, right, -0.10 * leap)
            return [(root, True)] + mark(g["spine"] + g["head"] + g["tail"] + all_limb_bones)

        created.append(create_procedural_action(rig, "strike", 18, strike_pose))

    # 6. STAGGER
    if "stagger" not in existing_names:
        def stagger_pose(u):
            tau = math.tau * u
            sway = math.sin(tau)
            root.location = world_delta_to_bone_loc(
                rig, root, (-fwd * rest_height * 0.06 + Vector((0.0, 0.0, -rest_height * 0.05)))
            )
            add_rot(rig, root, fwd, sway * 0.11)
            for b in g["spine"]:
                add_rot(rig, b, right, -0.05)
                add_rot(rig, b, up, sway * 0.08)
            for i, b in enumerate(g["head"]):
                add_rot(rig, b, right, -0.24 if i == 0 else -0.08)
                add_rot(rig, b, up, -sway * 0.16 if i == 0 else 0.0)
            for b in g["tail"]:
                add_rot(rig, b, right, -0.10)
            return [(root, True)] + mark(g["spine"] + g["head"] + g["tail"])

        created.append(create_procedural_action(rig, "stagger", 24, stagger_pose))

    # 7. DEATH
    if "death" not in existing_names:
        def death_pose(u):
            d = smoothstep(0.0, 0.88, u)
            root.location = world_delta_to_bone_loc(
                rig, root, Vector((0.0, 0.0, -rest_height * 0.30 * d))
            )
            add_rot(rig, root, fwd, 1.38 * d)
            add_rot(rig, root, right, -0.10 * d)
            for b in g["spine"]:
                add_rot(rig, b, right, -0.04 * d)
            for i, b in enumerate(g["head"]):
                add_rot(rig, b, right, -0.20 * d if i == 0 else 0.0)
            for leg in (g["fl"], g["fr"]):
                add_rot(rig, leg["upper"], right, 0.24 * d)
            for leg in (g["hl"], g["hr"]):
                add_rot(rig, leg["thigh"], right, -0.24 * d)
            for b in g["tail"]:
                add_rot(rig, b, right, -0.08 * d)
            return [(root, True)] + mark(g["spine"] + g["head"] + g["tail"] + all_limb_bones)

        created.append(create_procedural_action(rig, "death", 27, death_pose))

    return created
