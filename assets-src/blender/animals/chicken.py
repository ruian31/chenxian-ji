"""Build a realistic sculpted Chinese farm hen (农家土鸡) with layered plumage and articulated joints."""

import math
from mathutils import Vector

from sculpt_kit import (
    AnimalRig,
    SculptVolume,
    build_feather_blade,
    build_realistic_eye,
    link_mesh_object,
    make_organic_shader,
    make_pbr_material,
    make_spline_tube_bm,
    reset_scene,
)


def build_chicken():
    reset_scene()
    rig = AnimalRig("chicken")

    # Procedural 3D world-space materials (baked cleanly onto one shared PBR atlas)
    body_plume = make_organic_shader(
        "ChickenBodyPlumage",
        belly_srgb=(0.86, 0.77, 0.59),
        mid_srgb=(0.76, 0.59, 0.38),
        back_srgb=(0.56, 0.36, 0.20),
        z_range=(0.18, 0.45),
        grain_stretch=(55.0, 18.0, 55.0),
        mottle_scale=6.5,
        mottle_mix=0.28,
        ao_distance=0.14,
        ao_darkness=0.45,
        roughness_base=0.87,
        roughness_var=0.06,
        bump_strength=0.30,
        y_grad_range=(-0.24, 0.22),
        y_tint_srgb=(0.66, 0.43, 0.22),
        y_tint_amount=0.22,
    )
    hackle_plume = make_organic_shader(
        "ChickenHacklePlumage",
        belly_srgb=(0.84, 0.67, 0.42),
        mid_srgb=(0.72, 0.45, 0.20),
        back_srgb=(0.54, 0.28, 0.12),
        z_range=(0.34, 0.60),
        grain_stretch=(65.0, 65.0, 20.0),
        mottle_scale=8.5,
        mottle_mix=0.26,
        ao_distance=0.10,
        ao_darkness=0.40,
        roughness_base=0.86,
        roughness_var=0.06,
        bump_strength=0.28,
    )
    wing_plume = make_organic_shader(
        "ChickenWingPlumage",
        belly_srgb=(0.72, 0.49, 0.26),
        mid_srgb=(0.54, 0.31, 0.14),
        back_srgb=(0.34, 0.18, 0.09),
        z_range=(0.24, 0.42),
        grain_stretch=(62.0, 14.0, 62.0),
        mottle_scale=9.0,
        mottle_mix=0.32,
        ao_distance=0.12,
        ao_darkness=0.48,
        roughness_base=0.85,
        roughness_var=0.07,
        bump_strength=0.36,
    )
    tail_plume = make_organic_shader(
        "ChickenTailPlumage",
        belly_srgb=(0.56, 0.36, 0.19),
        mid_srgb=(0.34, 0.20, 0.11),
        back_srgb=(0.18, 0.12, 0.08),
        z_range=(0.34, 0.56),
        grain_stretch=(55.0, 16.0, 32.0),
        mottle_scale=7.5,
        mottle_mix=0.24,
        ao_distance=0.12,
        ao_darkness=0.42,
        roughness_base=0.80,
        roughness_var=0.08,
        bump_strength=0.34,
    )
    comb_mat = make_organic_shader(
        "ChickenCombFlesh",
        belly_srgb=(0.64, 0.10, 0.07),
        mid_srgb=(0.74, 0.13, 0.09),
        back_srgb=(0.58, 0.08, 0.06),
        z_range=(0.46, 0.67),
        grain_stretch=(95.0, 95.0, 95.0),
        mottle_scale=18.0,
        mottle_mix=0.18,
        ao_distance=0.06,
        ao_darkness=0.36,
        roughness_base=0.52,
        roughness_var=0.08,
        bump_strength=0.38,
    )
    beak_leg_mat = make_organic_shader(
        "ChickenKeratinBeakLeg",
        belly_srgb=(0.68, 0.45, 0.14),
        mid_srgb=(0.76, 0.53, 0.18),
        back_srgb=(0.56, 0.37, 0.12),
        z_range=(0.0, 0.58),
        grain_stretch=(70.0, 70.0, 160.0),
        mottle_scale=14.0,
        mottle_mix=0.16,
        ao_distance=0.07,
        ao_darkness=0.36,
        roughness_base=0.46,
        roughness_var=0.07,
        bump_strength=0.32,
    )
    claw_mat = make_organic_shader(
        "ChickenClaw",
        belly_srgb=(0.24, 0.18, 0.13),
        mid_srgb=(0.30, 0.23, 0.16),
        back_srgb=(0.20, 0.15, 0.10),
        z_range=(0.0, 0.04),
        grain_stretch=(60.0, 60.0, 60.0),
        roughness_base=0.40,
        bump_strength=0.15,
    )
    lid_mat = make_organic_shader(
        "ChickenEyelid",
        belly_srgb=(0.66, 0.38, 0.24),
        mid_srgb=(0.58, 0.28, 0.18),
        back_srgb=(0.46, 0.22, 0.14),
        z_range=(0.52, 0.60),
        grain_stretch=(80.0, 80.0, 80.0),
        roughness_base=0.65,
        bump_strength=0.20,
    )
    # Glossy dark-amber eyeball kept unbaked for crisp corneal specular catchlights
    eye_dark = make_pbr_material("ChickenEyeGloss", (0.04, 0.025, 0.015), roughness=0.05, coat=1.0)
    eye_iris = make_pbr_material("ChickenEyeIris", (0.42, 0.19, 0.04), roughness=0.08, coat=0.9)

    # ── 1. Sculpted Seamless Avian Torso ─────────────────────────────────────
    body = SculptVolume("ChickenBody", body_plume)
    # Continuous keel-to-rump spine silhouette (no egg/sphere lumpiness)
    body.tube(
        [
            (0.0, -0.175, 0.335, 0.095, 0.098),  # chest/crop front
            (0.0, -0.105, 0.295, 0.145, 0.138),  # full plump breast
            (0.0, -0.010, 0.305, 0.158, 0.142),  # mid-ribcage
            (0.0,  0.085, 0.330, 0.136, 0.125),  # saddle / rear ribs
            (0.0,  0.165, 0.368, 0.082, 0.082),  # tail cushion / uropygium
        ],
        sides=16,
        subdiv=4,
    )
    # Breast keel underside & gentle back contour
    body.ellipsoid((0.0, -0.075, 0.245), (0.118, 0.135, 0.088), rot_deg=(14, 0, 0))
    body.ellipsoid((0.0,  0.035, 0.365), (0.122, 0.135, 0.075), rot_deg=(-12, 0, 0))
    # Fluffy upper thigh cushions where drumsticks tuck into the body
    body.mirror_ellipsoid((0.082, 0.015, 0.235), (0.062, 0.082, 0.068), rot_deg=(-8, 12, 0))
    rig.add_body(body.build(voxel_size=0.008, smooth_iters=6, target_tris=1250))

    # ── 2. Layered Folded Wings (WingLeft / WingRight) ───────────────────────
    for side, label in [(-1, "Left"), (1, "Right")]:
        wing_pivot = (side * 0.112, -0.045, 0.352)
        with rig.joint(f"Wing{label}", wing_pivot):
            # Sleek sculpted wing base hugging the ribcage contour
            cov = SculptVolume(f"WingShoulder{label}", wing_plume)
            cov.tube(
                [
                    (side * 0.125, -0.095, 0.350, 0.025, 0.040),
                    (side * 0.150, -0.022, 0.338, 0.026, 0.052),
                    (side * 0.135,  0.052, 0.330, 0.018, 0.038),
                ],
                sides=12,
                subdiv=3,
            )
            cov.build(voxel_size=0.007, smooth_iters=5, target_tris=200)

            # Tier 1: upper wing coverts cleanly shingled outside the shoulder
            for idx in range(5):
                t = idx / 4.0
                base = (side * (0.156 + 0.006 * math.sin(t * math.pi)), -0.078 + 0.022 * t, 0.368 - 0.016 * t)
                tip = (side * (0.172 - 0.012 * t), 0.038 + 0.026 * t, 0.340 - 0.022 * t)
                build_feather_blade(
                    f"WingUpperCovert{label}_{idx}",
                    base,
                    tip,
                    width=0.028,
                    thickness=0.009,
                    arch=0.012,
                    roll_deg=side * (78 - 6 * t),
                    material=body_plume if idx < 2 else wing_plume,
                    cup=0.006,
                    segments=5,
                )

            # Tier 2: median secondary feathers (rich chestnut overlapping row)
            for idx in range(5):
                t = idx / 4.0
                base = (side * (0.162 - 0.008 * t), -0.034 + 0.022 * t, 0.342 - 0.016 * t)
                tip = (side * (0.156 - 0.022 * t), 0.105 + 0.020 * t, 0.318 - 0.015 * t)
                build_feather_blade(
                    f"WingSecondary{label}_{idx}",
                    base,
                    tip,
                    width=0.027,
                    thickness=0.0085,
                    arch=0.012,
                    roll_deg=side * (82 - 6 * t),
                    material=wing_plume,
                    cup=0.006,
                    segments=6,
                )

            # Tier 3: long pointed primary flight feathers sweeping past the flank toward the rump
            for idx in range(5):
                t = idx / 4.0
                base = (side * (0.148 - 0.010 * t), 0.018 + 0.016 * t, 0.320 - 0.012 * t)
                tip = (side * (0.118 - 0.024 * t), 0.178 + 0.018 * t, 0.322 + 0.010 * t)
                build_feather_blade(
                    f"WingPrimary{label}_{idx}",
                    base,
                    tip,
                    width=0.024,
                    thickness=0.0075,
                    arch=0.010,
                    roll_deg=side * (85 - 7 * t),
                    material=wing_plume if idx < 2 else tail_plume,
                    cup=0.005,
                    segments=6,
                )

    # ── 3. Head, S-Curved Neck, Beak, Serrated Comb, Wattles, Eyes ───────────
    with rig.joint("HeadPivot", (0.0, -0.095, 0.338)):
        hn = SculptVolume("ChickenNeckHead", hackle_plume)
        # Graceful S-curved neck flowing out of a broad smooth hackle collar (zero step at nape!)
        hn.tube(
            [
                (0.0, -0.068, 0.325, 0.118, 0.110),  # draped back smoothly over upper back/breast
                (0.0, -0.132, 0.378, 0.096, 0.094),  # smooth hackle shoulder cape
                (0.0, -0.172, 0.458, 0.064, 0.068),  # slender mid-neck
                (0.0, -0.188, 0.518, 0.056, 0.062),  # upper throat
                (0.0, -0.208, 0.556, 0.064, 0.067),  # cranium
                (0.0, -0.252, 0.546, 0.042, 0.044),  # facial taper toward beak
            ],
            sides=14,
            subdiv=4,
        )
        # Sculpted cheeks & brow ridge for realistic avian head shape
        hn.mirror_ellipsoid((0.044, -0.214, 0.542), (0.032, 0.045, 0.034), rot_deg=(0, 8, -14))
        hn.ellipsoid((0.0, -0.200, 0.576), (0.052, 0.066, 0.042), rot_deg=(-8, 0, 0))
        hn.build(voxel_size=0.006, smooth_iters=5, target_tris=820)

        # Two-part curved keratin beak (arched upper mandible + shorter lower mandible)
        upper_beak = make_spline_tube_bm(
            [
                (0.0, -0.246, 0.552, 0.027, 0.022),
                (0.0, -0.285, 0.550, 0.022, 0.017),
                (0.0, -0.324, 0.538, 0.013, 0.011),
                (0.0, -0.354, 0.517, 0.003, 0.003),
            ],
            sides=10,
            subdiv=3,
        )
        link_mesh_object("UpperBeak", upper_beak, beak_leg_mat, smooth=True)

        lower_beak = make_spline_tube_bm(
            [
                (0.0, -0.248, 0.530, 0.023, 0.013),
                (0.0, -0.288, 0.527, 0.017, 0.010),
                (0.0, -0.332, 0.520, 0.004, 0.004),
            ],
            sides=10,
            subdiv=3,
        )
        link_mesh_object("LowerBeak", lower_beak, beak_leg_mat, smooth=True)

        # Continuous sculpted fleshy serrated comb (5 organic peaks leaning subtly)
        comb = SculptVolume("Comb", comb_mat)
        comb.tube(
            [
                (0.000, -0.262, 0.592, 0.010, 0.014),
                (0.003, -0.228, 0.606, 0.012, 0.020),
                (0.005, -0.190, 0.610, 0.012, 0.022),
                (0.004, -0.154, 0.602, 0.011, 0.018),
            ],
            sides=10,
            subdiv=3,
        )
        # 5 organic serrated comb points
        serrations = [
            (0.002, -0.254, 0.600, 0.004, -0.264, 0.634, 0.011, 0.006),
            (0.004, -0.232, 0.608, 0.007, -0.236, 0.654, 0.013, 0.006),
            (0.006, -0.206, 0.612, 0.010, -0.205, 0.666, 0.014, 0.006),
            (0.006, -0.180, 0.610, 0.009, -0.174, 0.656, 0.013, 0.006),
            (0.004, -0.156, 0.602, 0.006, -0.144, 0.636, 0.012, 0.006),
        ]
        for x0, y0, z0, x1, y1, z1, r0, r1 in serrations:
            comb.capsule((x0, y0, z0), (x1, y1, z1), r0, r1, segs=10, rings=4)
        comb.build(voxel_size=0.0045, smooth_iters=4, target_tris=320)

        # Paired pendant fleshy wattles + small cheek earlobes
        wattles = SculptVolume("Wattles", comb_mat)
        for side in (-1, 1):
            wattles.capsule((side * 0.014, -0.258, 0.518), (side * 0.020, -0.266, 0.476), 0.014, 0.017, segs=10, rings=4)
            wattles.ellipsoid((side * 0.062, -0.194, 0.532), (0.010, 0.016, 0.018), rot_deg=(0, side * 12, 0))
        wattles.build(voxel_size=0.004, smooth_iters=4, target_tris=200)

        # Realistic recessed side-set eyes with eyelids + glossy cornea
        for side in (-1, 1):
            eye_objs = build_realistic_eye(
                f"ChickenEye_{side}",
                pos=(side * 0.060, -0.226, 0.562),
                radius=0.0145,
                out_dir=(side * 0.86, -0.45, 0.14),
                lid_mat=lid_mat,
                eye_mat=eye_dark,
                iris_mat=eye_iris,
            )
            # Keep eyeball and iris glossy unbaked; bake eyelids into atlas
            rig.mark_unbaked(eye_objs[:2])

    # ── 4. Fanned Layered Tail Feathers (TailPivot) ──────────────────────────
    with rig.joint("TailPivot", (0.0, 0.148, 0.368)):
        # Soft rump feather cushion at base of tail
        rump = SculptVolume("TailCushion", body_plume)
        rump.ellipsoid((0.0, 0.172, 0.382), (0.072, 0.068, 0.056), rot_deg=(-22, 0, 0))
        rump.build(voxel_size=0.007, smooth_iters=4, target_tris=180)

        # 9 fanned rectrices arranged in classic inverted-V tent rising backward & up
        for i in range(9):
            u = (i - 4) / 4.0  # -1 .. +1
            abs_u = abs(u)
            base = (u * 0.036, 0.172 + 0.015 * (1.0 - abs_u), 0.388 - 0.022 * abs_u)
            tip = (u * 0.088, 0.340 - 0.028 * abs_u, 0.555 - 0.095 * abs_u)
            build_feather_blade(
                f"TailRectrix_{i}",
                base,
                tip,
                width=0.029 - 0.004 * abs_u,
                thickness=0.008,
                arch=0.018,
                roll_deg=u * 58.0,
                material=tail_plume if abs_u < 0.72 else wing_plume,
                cup=0.006,
                segments=6,
            )

        # 4 softer curved saddle / upper tail coverts draping gracefully over the tail base
        for side in (-1, 1):
            for k in range(2):
                base = (side * (0.022 + 0.022 * k), 0.145, 0.398 - 0.012 * k)
                tip = (side * (0.048 + 0.024 * k), 0.278 - 0.018 * k, 0.455 - 0.038 * k)
                build_feather_blade(
                    f"TailCovert_{side}_{k}",
                    base,
                    tip,
                    width=0.026,
                    thickness=0.008,
                    arch=0.020,
                    roll_deg=side * (35 + 20 * k),
                    material=wing_plume,
                    cup=0.005,
                    segments=5,
                )

    # ── 5. Articulated Avian Legs (Drumstick -> Backward Hock -> Tarsus -> 4 Toes) ──
    for side, label in [(-1, "Left"), (1, "Right")]:
        x = side * 0.078
        hip = (x, 0.005, 0.242)
        hock = (x, 0.034, 0.138)
        ankle = (x, -0.006, 0.018)
        with rig.joint(f"Front{label}", hip):
            # Feathered upper drumstick tapering cleanly to the hock joint
            drum = SculptVolume(f"Drumstick{label}", body_plume)
            drum.tube(
                [
                    (x, 0.000, 0.268, 0.052, 0.056),
                    (x, 0.012, 0.212, 0.040, 0.044),
                    (x, 0.030, 0.155, 0.020, 0.022),
                ],
                sides=12,
                subdiv=3,
            )
            drum.build(voxel_size=0.006, smooth_iters=4, target_tris=200)

            # Slender scaly tarsus + hock knob angling down to foot pad
            tarsus_bm = make_spline_tube_bm(
                [
                    (x, 0.032, 0.152, 0.017, 0.018),
                    (x, 0.035, 0.136, 0.016, 0.018),  # hock joint
                    (x, 0.016, 0.078, 0.012, 0.013),
                    (x, -0.006, 0.018, 0.014, 0.012),  # foot pad
                ],
                sides=10,
                subdiv=3,
            )
            link_mesh_object(f"Tarsus{label}", tarsus_bm, beak_leg_mat, smooth=True)

            # 3 splayed forward toes + 1 rear hallux toe resting cleanly on z = 0.0
            toes = [
                # (dx_tip, dy_tip, radius_base)
                (-0.032, -0.072, 0.0085),
                ( 0.000, -0.094, 0.0095),
                ( 0.032, -0.072, 0.0085),
                ( 0.000,  0.042, 0.0075),  # rear hallux
            ]
            for tidx, (dx, dy, r0) in enumerate(toes):
                mid = (x + dx * 0.55, ankle[1] + dy * 0.55, 0.011)
                tip = (x + dx, ankle[1] + dy, 0.006)
                toe_bm = make_spline_tube_bm(
                    [
                        (x, ankle[1], 0.015, r0, r0 * 0.9),
                        (mid[0], mid[1], 0.010, r0 * 0.82, r0 * 0.72),
                        (tip[0], tip[1], 0.006, r0 * 0.58, r0 * 0.55),
                    ],
                    sides=8,
                    subdiv=2,
                )
                link_mesh_object(f"Toe{label}_{tidx}", toe_bm, beak_leg_mat, smooth=True)

                # Small curved dark keratin claw at tip of each toe
                claw_dir = Vector((dx, dy, 0.0)).normalized()
                claw_tip = Vector(tip) + claw_dir * 0.015 + Vector((0.0, 0.0, -0.004))
                claw_bm = make_spline_tube_bm(
                    [
                        (tip[0], tip[1], 0.006, r0 * 0.50),
                        (tip[0] + claw_dir.x * 0.008, tip[1] + claw_dir.y * 0.008, 0.0055, r0 * 0.34),
                        (claw_tip.x, claw_tip.y, max(0.001, claw_tip.z), 0.0018),
                    ],
                    sides=6,
                    subdiv=2,
                )
                link_mesh_object(f"Claw{label}_{tidx}", claw_bm, claw_mat, smooth=True)

    rig.export(tex_size=512)


if __name__ == "__main__":
    build_chicken()
