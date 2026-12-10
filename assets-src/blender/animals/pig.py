"""Build a realistic sculpted farm pig (农家家猪) with wedge snout, drooping ears, and cloven trotters."""

from sculpt_kit import (
    AnimalRig,
    SculptVolume,
    build_cloven_hoof,
    build_cupped_ear,
    build_realistic_eye,
    link_mesh_object,
    make_organic_shader,
    make_pbr_material,
    make_spline_tube_bm,
    reset_scene,
)


def build_pig():
    reset_scene()
    rig = AnimalRig("pig")

    # Natural earthy dusty-peach pig skin (warm rosy-tan with subtle mottled back & dusty lower belly)
    skin_mat = make_organic_shader(
        "PigHideSkin",
        belly_srgb=(0.66, 0.47, 0.40),
        mid_srgb=(0.78, 0.56, 0.47),
        back_srgb=(0.64, 0.43, 0.36),
        z_range=(0.14, 0.78),
        grain_stretch=(48.0, 22.0, 48.0),
        mottle_scale=4.5,
        mottle_mix=0.32,
        ao_distance=0.20,
        ao_darkness=0.42,
        roughness_base=0.75,
        roughness_var=0.07,
        bump_strength=0.28,
        y_grad_range=(-0.48, 0.45),
        y_tint_srgb=(0.58, 0.40, 0.34),
        y_tint_amount=0.16,
    )
    # Rosier, slightly moist tactile snout disk
    snout_mat = make_organic_shader(
        "PigSnoutDisk",
        belly_srgb=(0.68, 0.36, 0.33),
        mid_srgb=(0.76, 0.43, 0.39),
        back_srgb=(0.64, 0.33, 0.30),
        z_range=(0.34, 0.50),
        grain_stretch=(95.0, 95.0, 95.0),
        mottle_scale=16.0,
        mottle_mix=0.18,
        ao_distance=0.08,
        ao_darkness=0.38,
        roughness_base=0.36,
        roughness_var=0.06,
        bump_strength=0.32,
    )
    ear_mat = make_organic_shader(
        "PigEarSkin",
        belly_srgb=(0.78, 0.48, 0.43),
        mid_srgb=(0.72, 0.48, 0.41),
        back_srgb=(0.62, 0.41, 0.35),
        z_range=(0.45, 0.70),
        grain_stretch=(55.0, 32.0, 55.0),
        mottle_scale=8.0,
        mottle_mix=0.20,
        ao_distance=0.12,
        ao_darkness=0.40,
        roughness_base=0.72,
        bump_strength=0.22,
    )
    nostril_mat = make_organic_shader(
        "PigNostril",
        belly_srgb=(0.12, 0.045, 0.045),
        mid_srgb=(0.16, 0.065, 0.065),
        back_srgb=(0.10, 0.04, 0.04),
        z_range=(0.35, 0.49),
        roughness_base=0.40,
        bump_strength=0.0,
    )
    trotter_mat = make_organic_shader(
        "PigClovenTrotter",
        belly_srgb=(0.17, 0.13, 0.11),
        mid_srgb=(0.23, 0.18, 0.145),
        back_srgb=(0.29, 0.22, 0.175),
        z_range=(0.0, 0.10),
        grain_stretch=(55.0, 55.0, 20.0),
        ao_distance=0.08,
        ao_darkness=0.40,
        roughness_base=0.44,
        roughness_var=0.08,
        bump_strength=0.22,
    )
    lid_mat = make_organic_shader(
        "PigEyelid",
        belly_srgb=(0.60, 0.38, 0.32),
        mid_srgb=(0.54, 0.34, 0.28),
        back_srgb=(0.46, 0.28, 0.23),
        z_range=(0.46, 0.56),
        roughness_base=0.72,
        bump_strength=0.18,
    )
    eye_dark = make_pbr_material("PigEyeCornea", (0.045, 0.025, 0.018), roughness=0.05, coat=1.0)

    # ── 1. Sculpted Porcine Torso (Smooth Arched Back, Round Belly, Plump Hams) ─
    body = SculptVolume("PigBody", skin_mat)
    # Continuous smooth arched-spine barrel torso (no protruding dorsal loaf!)
    body.tube(
        [
            (0.0, -0.25, 0.49, 0.21, 0.22),  # thick shoulder front
            (0.0, -0.10, 0.52, 0.27, 0.26),  # broad sturdy shoulders
            (0.0,  0.12, 0.53, 0.30, 0.285), # gently arched loin & full barrel ribcage
            (0.0,  0.34, 0.52, 0.285, 0.27), # plump hindquarters
            (0.0,  0.49, 0.48, 0.185, 0.195),# smooth rounded rump / hams
        ],
        sides=18,
        subdiv=4,
    )
    # Smoothly blended deep barrel belly (continuous curve, no boxy slab)
    body.ellipsoid((0.0, 0.11, 0.37), (0.25, 0.33, 0.155), rot_deg=(-3, 0, 0))
    # Broad muscular shoulder pads & heavy rounded hams cupping the leg pivots smoothly
    body.mirror_ellipsoid((0.17, -0.16, 0.45), (0.12, 0.15, 0.17), rot_deg=(8, 6, 0))
    body.mirror_ellipsoid((0.175, 0.37, 0.46), (0.135, 0.18, 0.185), rot_deg=(-10, -5, 0))
    rig.add_body(body.build(voxel_size=0.012, smooth_iters=8, target_tris=1850))

    # ── 2. Wedge-Shaped Porcine Head, Jowls, Crisp Rooting Snout Disk, Eyes ──
    with rig.joint("HeadPivot", (0.0, -0.165, 0.490)):
        hn = SculptVolume("PigNeckHead", skin_mat)
        # Thick fleshy neck & jowl collar tucked inside shoulders (zero seam when rooting down)
        hn.tube(
            [
                (0.0, -0.10, 0.495, 0.215, 0.225),  # deep shoulder anchor
                (0.0, -0.22, 0.495, 0.205, 0.210),  # thick fleshy neck
                (0.0, -0.34, 0.488, 0.178, 0.176),  # cranium / cheek width
                (0.0, -0.44, 0.448, 0.118, 0.110),  # sloped nasal bridge taper
                (0.0, -0.515, 0.425, 0.082, 0.076), # sleek snout shaft behind the flat disk
            ],
            sides=16,
            subdiv=4,
        )
        # Gently sloped forehead crown, soft jowls, and tucked lower jaw under the snout
        hn.ellipsoid((0.0, -0.275, 0.580), (0.138, 0.130, 0.092), rot_deg=(-22, 0, 0))
        hn.mirror_ellipsoid((0.125, -0.285, 0.405), (0.088, 0.118, 0.095), rot_deg=(-10, 10, -10))
        hn.capsule((0.0, -0.26, 0.360), (0.0, -0.470, 0.352), 0.108, 0.068, segs=12, rings=4)
        # Subtle upper brow ridges sitting above the visible eyes
        hn.mirror_ellipsoid((0.118, -0.352, 0.548), (0.042, 0.056, 0.028), rot_deg=(-16, 16, -10))
        hn.build(voxel_size=0.010, smooth_iters=6, target_tris=1250)

        # Clean smooth lofted flat-fronted oval rooting snout disk (silky raised rim, zero bevel artifacts!)
        snout_bm = make_spline_tube_bm(
            [
                (0.0, -0.495, 0.427, 0.082, 0.072),
                (0.0, -0.525, 0.426, 0.088, 0.077),
                (0.0, -0.550, 0.425, 0.095, 0.081),  # flared rim of rooting disk
                (0.0, -0.563, 0.424, 0.091, 0.077),  # soft rounded front bevel
                (0.0, -0.569, 0.423, 0.076, 0.064),  # flat front disk edge
                (0.0, -0.570, 0.423, 0.032, 0.028),  # flat front disk center
            ],
            sides=22,
            subdiv=2,
            cap_start=True,
            cap_end=True,
        )
        link_mesh_object("PigSnoutDisk", snout_bm, snout_mat, smooth=True)

        # Clearly visible recessed vertical-oval nostrils on the flat snout face
        for side in (-1, 1):
            nos = SculptVolume(f"PigNostril_{side}", nostril_mat)
            nos.ellipsoid((side * 0.034, -0.571, 0.427), (0.016, 0.010, 0.025), rot_deg=(-5, side * 12, 0))
            nos.build(voxel_size=0.0045, smooth_iters=3, target_tris=80)

            # Clearly visible intelligent dark pig eyes seated outside the cheek under the brow!
            eye_objs = build_realistic_eye(
                f"PigEye_{side}",
                pos=(side * 0.148, -0.365, 0.506),
                radius=0.022,
                out_dir=(side * 0.80, -0.58, 0.06),
                lid_mat=lid_mat,
                eye_mat=eye_dark,
            )
            rig.mark_unbaked(eye_objs[:1])

    # Articulated broad, forward-flopping cupped leaf ears parented to HeadPivot
    for side, label in [(-1, "Left"), (1, "Right")]:
        ear_pivot = (side * 0.122, -0.248, 0.605)
        with rig.joint(f"Ear{label}", ear_pivot, parent_name="HeadPivot"):
            build_cupped_ear(
                f"PigEar{label}",
                base=(side * 0.110, -0.242, 0.605),
                tip=(side * 0.228, -0.478, 0.528),
                width=0.112,
                thickness=0.014,
                cup_depth=0.030,
                forward_vec=(side * 0.14, -0.28, -0.95),
                material=ear_mat,
                segments=8,
            )

    # ── 3. Four Sturdy Jointed Porcine Legs + Cloven Trotters ─────────────────
    for side, label in [(-1, "Left"), (1, "Right")]:
        x = side * 0.162

        # Front leg: muscular shoulder -> elbow tuck -> sturdy forearm -> pastern -> cloven trotter
        front_hip = (x, -0.170, 0.395)
        with rig.joint(f"Front{label}", front_hip):
            leg = SculptVolume(f"PigFrontLeg{label}", skin_mat)
            leg.tube(
                [
                    (x, -0.170, 0.425, 0.102, 0.112),
                    (x, -0.145, 0.295, 0.076, 0.082),
                    (x, -0.165, 0.195, 0.055, 0.059),
                    (x, -0.160, 0.105, 0.045, 0.048),
                    (x, -0.182, 0.052, 0.042, 0.045),
                ],
                sides=12,
                subdiv=3,
            )
            leg.build(voxel_size=0.009, smooth_iters=5, target_tris=380)
            build_cloven_hoof(
                f"PigFrontTrotter{label}",
                ankle_pos=(x, -0.185, 0.058),
                toe_length=0.095,
                toe_width=0.070,
                hoof_height=0.062,
                material=trotter_mat,
                dewclaw_scale=0.38,
            )

        # Hind leg: plump ham/thigh -> stifle -> backward porcine hock -> shank -> cloven trotter
        hind_hip = (x, 0.372, 0.415)
        with rig.joint(f"Hind{label}", hind_hip):
            leg = SculptVolume(f"PigHindLeg{label}", skin_mat)
            leg.tube(
                [
                    (x, 0.372, 0.445, 0.114, 0.128),
                    (x, 0.335, 0.315, 0.086, 0.100),
                    (x, 0.432, 0.205, 0.058, 0.065),
                    (x, 0.412, 0.105, 0.045, 0.049),
                    (x, 0.388, 0.052, 0.042, 0.045),
                ],
                sides=12,
                subdiv=3,
            )
            leg.ellipsoid((x, 0.452, 0.215), (0.036, 0.044, 0.046), rot_deg=(-20, 0, 0))
            leg.build(voxel_size=0.009, smooth_iters=5, target_tris=420)
            build_cloven_hoof(
                f"PigHindTrotter{label}",
                ankle_pos=(x, 0.386, 0.058),
                toe_length=0.095,
                toe_width=0.070,
                hoof_height=0.062,
                material=trotter_mat,
                dewclaw_scale=0.38,
            )

    # ── 4. Tapered Corkscrew Porcine Tail (TailPivot) ────────────────────────
    with rig.joint("TailPivot", (0.0, 0.505, 0.545)):
        tail_bm = make_spline_tube_bm(
            [
                (0.000, 0.485, 0.545, 0.027),
                (0.015, 0.565, 0.565, 0.019),
                (0.066, 0.615, 0.602, 0.015),
                (0.090, 0.630, 0.658, 0.013),
                (0.042, 0.620, 0.692, 0.011),
                (0.008, 0.592, 0.652, 0.009),
                (0.036, 0.582, 0.622, 0.008),
                (0.064, 0.598, 0.628, 0.004),
            ],
            sides=10,
            subdiv=4,
        )
        link_mesh_object("PigCurledTail", tail_bm, skin_mat, smooth=True)

    rig.export(tex_size=512)


if __name__ == "__main__":
    build_pig()
