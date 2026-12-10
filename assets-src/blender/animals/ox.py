"""Build a realistic sculpted Chinese yellow farm ox (农家黄牛) with bovine musculature and cloven hooves."""

import math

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


def build_ox():
    reset_scene()
    rig = AnimalRig("ox")

    # Authentic Chinese yellow cattle (中华黄牛): warm golden-tawny chestnut with soft countershading
    hide_mat = make_organic_shader(
        "OxTawnyHide",
        belly_srgb=(0.64, 0.43, 0.22),
        mid_srgb=(0.56, 0.33, 0.15),
        back_srgb=(0.35, 0.18, 0.08),
        z_range=(0.45, 1.40),
        grain_stretch=(38.0, 12.0, 38.0),
        mottle_scale=3.8,
        mottle_mix=0.22,
        ao_distance=0.24,
        ao_darkness=0.42,
        roughness_base=0.86,
        roughness_var=0.06,
        bump_strength=0.30,
        y_grad_range=(-0.82, -0.18),
        y_tint_srgb=(0.30, 0.16, 0.075),
        y_tint_amount=0.26,
    )
    # Damp, pebbly dark bovine nose pad (rhinarium)
    nose_pad_mat = make_organic_shader(
        "OxDampNose",
        belly_srgb=(0.15, 0.11, 0.095),
        mid_srgb=(0.19, 0.14, 0.12),
        back_srgb=(0.13, 0.09, 0.08),
        z_range=(0.90, 1.12),
        grain_stretch=(115.0, 115.0, 115.0),
        mottle_scale=20.0,
        mottle_mix=0.18,
        ao_distance=0.08,
        ao_darkness=0.44,
        roughness_base=0.28,
        roughness_var=0.06,
        bump_strength=0.38,
    )
    nostril_mat = make_organic_shader(
        "OxNostrilCavity",
        belly_srgb=(0.03, 0.02, 0.02),
        mid_srgb=(0.04, 0.025, 0.02),
        back_srgb=(0.025, 0.018, 0.016),
        z_range=(0.92, 1.10),
        roughness_base=0.45,
        bump_strength=0.0,
    )
    ear_mat = make_organic_shader(
        "OxEarSkin",
        belly_srgb=(0.62, 0.41, 0.25),
        mid_srgb=(0.48, 0.27, 0.13),
        back_srgb=(0.34, 0.18, 0.085),
        z_range=(1.20, 1.42),
        grain_stretch=(45.0, 22.0, 45.0),
        ao_distance=0.12,
        ao_darkness=0.42,
        roughness_base=0.84,
        bump_strength=0.24,
    )
    # Ringed bone-ivory horn darkening smoothly toward charcoal-brown tips
    horn_mat = make_organic_shader(
        "OxHornKeratin",
        belly_srgb=(0.76, 0.67, 0.50),
        mid_srgb=(0.56, 0.46, 0.32),
        back_srgb=(0.17, 0.12, 0.085),
        z_range=(1.38, 1.70),
        grain_stretch=(42.0, 42.0, 14.0),
        mottle_scale=10.0,
        mottle_mix=0.14,
        ao_distance=0.12,
        ao_darkness=0.35,
        roughness_base=0.36,
        roughness_var=0.06,
        bump_strength=0.26,
    )
    hoof_mat = make_organic_shader(
        "OxClovenHoof",
        belly_srgb=(0.15, 0.12, 0.095),
        mid_srgb=(0.20, 0.16, 0.125),
        back_srgb=(0.25, 0.20, 0.15),
        z_range=(0.0, 0.14),
        grain_stretch=(55.0, 55.0, 16.0),
        ao_distance=0.10,
        ao_darkness=0.40,
        roughness_base=0.42,
        roughness_var=0.07,
        bump_strength=0.24,
    )
    switch_mat = make_organic_shader(
        "OxTailSwitch",
        belly_srgb=(0.12, 0.075, 0.045),
        mid_srgb=(0.18, 0.11, 0.065),
        back_srgb=(0.25, 0.15, 0.085),
        z_range=(0.25, 0.56),
        grain_stretch=(75.0, 75.0, 14.0),
        ao_distance=0.12,
        ao_darkness=0.42,
        roughness_base=0.88,
        bump_strength=0.38,
    )
    lid_mat = make_organic_shader(
        "OxEyelid",
        belly_srgb=(0.30, 0.17, 0.085),
        mid_srgb=(0.23, 0.12, 0.060),
        back_srgb=(0.16, 0.08, 0.042),
        z_range=(1.18, 1.32),
        roughness_base=0.72,
        bump_strength=0.18,
    )
    eye_dark = make_pbr_material("OxEyeCornea", (0.045, 0.025, 0.014), roughness=0.05, coat=1.0)

    # ── 1. Sculpted Seamless Bovine Torso (Withers, Ribcage, Flank, Sleek Rump) ──
    body = SculptVolume("OxBody", hide_mat)
    # Main spine & ribcage tube ending cleanly at the buttocks (no protruding rear lump!)
    body.tube(
        [
            (0.0, -0.50, 1.05, 0.27, 0.29),  # front chest / shoulder entrance
            (0.0, -0.32, 1.12, 0.35, 0.34),  # broad muscular shoulders
            (0.0, -0.02, 1.06, 0.38, 0.35),  # deep barrel ribcage
            (0.0,  0.28, 1.08, 0.34, 0.32),  # gently tucked flank/loin
            (0.0,  0.55, 1.11, 0.31, 0.29),  # sculpted hindquarters / croup
            (0.0,  0.69, 1.04, 0.20, 0.22),  # sleek sloped buttocks (tucked cleanly over hind legs)
        ],
        sides=18,
        subdiv=4,
    )
    # Prominent bovine withers hump (authentic yellow ox shoulder contour)
    body.ellipsoid((0.0, -0.33, 1.34), (0.20, 0.24, 0.15), rot_deg=(12, 0, 0))
    # Subtle dorsal spine ridge dipping gently behind withers and rising to sacrum
    body.capsule((0.0, -0.24, 1.33), (0.0, 0.54, 1.32), 0.135, 0.140, segs=14, rings=5)
    # Deep brisket & hanging chest dewlap fold
    body.tube(
        [
            (0.0, -0.56, 0.80, 0.11, 0.14),
            (0.0, -0.36, 0.72, 0.15, 0.13),
            (0.0, -0.10, 0.73, 0.20, 0.13),
        ],
        sides=12,
        subdiv=3,
    )
    # Smooth barrel belly fullness
    body.ellipsoid((0.0, 0.08, 0.80), (0.30, 0.36, 0.17), rot_deg=(-4, 0, 0))
    # Muscular scapula/shoulders & rounded buttocks cupping the leg pivots smoothly
    body.mirror_ellipsoid((0.23, -0.35, 1.01), (0.15, 0.21, 0.23), rot_deg=(8, 6, 0))
    body.mirror_ellipsoid((0.22,  0.54, 1.01), (0.16, 0.22, 0.24), rot_deg=(-10, -5, 0))
    # Subtle bovine hook (hip) & pin bones on croup
    body.mirror_ellipsoid((0.23, 0.42, 1.24), (0.085, 0.12, 0.08), rot_deg=(-6, 16, 0))
    body.mirror_ellipsoid((0.12, 0.67, 1.20), (0.075, 0.085, 0.080), rot_deg=(-8, 8, 0))
    rig.add_body(body.build(voxel_size=0.017, smooth_iters=7, target_tris=2050))

    # ── 2. Head, Muscular Neck, Dewlap, Horns, Cupped Ears, Seamless Muzzle ──
    with rig.joint("HeadPivot", (0.0, -0.34, 1.11)):
        hn = SculptVolume("OxNeckHead", hide_mat)
        # Muscular neck anchored deep inside chest so grazing 70 deg never exposes a gap
        hn.tube(
            [
                (0.0, -0.26, 1.12, 0.27, 0.30),  # inner shoulder anchor
                (0.0, -0.47, 1.17, 0.24, 0.28),  # deep mid-neck
                (0.0, -0.68, 1.23, 0.20, 0.23),  # upper neck / poll transition
                (0.0, -0.82, 1.27, 0.18, 0.20),  # cranium / poll
            ],
            sides=16,
            subdiv=4,
        )
        # Dorsal neck crest + graceful hanging throat dewlap
        hn.capsule((0.0, -0.35, 1.33), (0.0, -0.74, 1.37), 0.125, 0.105, segs=12, rings=4)
        hn.tube(
            [
                (0.0, -0.42, 0.86, 0.085, 0.13),
                (0.0, -0.62, 0.90, 0.070, 0.12),
                (0.0, -0.80, 1.00, 0.065, 0.095),
            ],
            sides=10,
            subdiv=3,
        )
        # Sculpted bovine skull: broad poll -> distinct brow stop -> tapered nasal bridge -> squared muzzle
        hn.tube(
            [
                (0.0, -0.80, 1.32, 0.182, 0.145),  # broad poll / forehead between horns
                (0.0, -0.94, 1.24, 0.158, 0.138),  # orbital / brow region
                (0.0, -1.07, 1.11, 0.126, 0.118),  # sleek tapered bridge of nose
                (0.0, -1.17, 1.03, 0.132, 0.108),  # wide squared bovine muzzle
            ],
            sides=14,
            subdiv=3,
        )
        # Prominent supraorbital brow ridges, clean blended cheek/jawline, and distinct lower jaw/chin
        hn.mirror_ellipsoid((0.128, -0.91, 1.295), (0.064, 0.088, 0.052), rot_deg=(-18, 16, -10))
        hn.mirror_ellipsoid((0.120, -0.86, 1.125), (0.076, 0.125, 0.102), rot_deg=(-15, 6, -6))
        hn.capsule((0.0, -0.86, 1.04), (0.0, -1.14, 0.96), 0.105, 0.088, segs=12, rings=4)
        hn.build(voxel_size=0.013, smooth_iters=6, target_tris=1550)

        # Clean flush damp bovine nose pad (rhinarium) + lower lip sitting smoothly on muzzle front
        pad = SculptVolume("OxNosePad", nose_pad_mat)
        pad.ellipsoid((0.0, -1.210, 1.028), (0.124, 0.044, 0.082), rot_deg=(-18, 0, 0))
        pad.ellipsoid((0.0, -1.186, 0.962), (0.088, 0.052, 0.038), rot_deg=(-10, 0, 0))
        pad.build(voxel_size=0.008, smooth_iters=4, target_tris=260)

        for side in (-1, 1):
            # Recessed oblique bovine nostrils cleanly seated on the damp nose pad
            nos = SculptVolume(f"OxNostril_{side}", nostril_mat)
            nos.ellipsoid((side * 0.068, -1.242, 1.044), (0.025, 0.014, 0.018), rot_deg=(-16, side * -28, side * 18))
            nos.build(voxel_size=0.006, smooth_iters=3, target_tris=90)

            # Smoothly curving, multi-ring tapered bovine horns sweeping outward, forward & up
            horn_bm = make_spline_tube_bm(
                [
                    (side * 0.125, -0.785, 1.395, 0.056, 0.052),
                    (side * 0.218, -0.798, 1.432, 0.047, 0.044),
                    (side * 0.320, -0.825, 1.495, 0.038, 0.036),
                    (side * 0.395, -0.870, 1.585, 0.026, 0.025),
                    (side * 0.428, -0.902, 1.695, 0.007, 0.007),
                ],
                sides=14,
                subdiv=4,
                ring_waves=0.045,
                ring_freq=9.0,
            )
            link_mesh_object(f"OxHorn_{side}", horn_bm, horn_mat, smooth=True)

            # Expressive side-set bovine eyes framed cleanly under brow ridge
            eye_objs = build_realistic_eye(
                f"OxEye_{side}",
                pos=(side * 0.152, -0.945, 1.245),
                radius=0.031,
                out_dir=(side * 0.84, -0.50, 0.08),
                lid_mat=lid_mat,
                eye_mat=eye_dark,
            )
            rig.mark_unbaked(eye_objs[:1])

    # Articulated cupped bovine ears parented to HeadPivot
    for side, label in [(-1, "Left"), (1, "Right")]:
        ear_pivot = (side * 0.162, -0.768, 1.310)
        with rig.joint(f"Ear{label}", ear_pivot, parent_name="HeadPivot"):
            build_cupped_ear(
                f"OxEar{label}",
                base=(side * 0.145, -0.768, 1.310),
                tip=(side * 0.405, -0.815, 1.285),
                width=0.086,
                thickness=0.018,
                cup_depth=0.032,
                forward_vec=(0.0, -1.0, -0.10),
                material=ear_mat,
                segments=7,
            )

    # ── 3. Four Anatomically Jointed Bovine Legs + Split Cloven Hooves ────────
    for side, label in [(-1, "Left"), (1, "Right")]:
        x = side * 0.238

        # Front leg: upper arm -> elbow -> forearm -> knee (carpus) -> cannon -> pastern -> cloven hoof
        front_hip = (x, -0.370, 0.96)
        with rig.joint(f"Front{label}", front_hip):
            leg = SculptVolume(f"OxFrontLeg{label}", hide_mat)
            leg.tube(
                [
                    (x, -0.370, 1.01, 0.142, 0.152),
                    (x, -0.328, 0.72, 0.108, 0.122),
                    (x, -0.352, 0.56, 0.080, 0.086),
                    (x, -0.360, 0.43, 0.068, 0.074),
                    (x, -0.350, 0.21, 0.052, 0.056),
                    (x, -0.346, 0.15, 0.056, 0.060),
                    (x, -0.388, 0.075, 0.049, 0.054),
                ],
                sides=14,
                subdiv=3,
            )
            leg.build(voxel_size=0.011, smooth_iters=5, target_tris=520)
            build_cloven_hoof(
                f"OxFrontHoof{label}",
                ankle_pos=(x, -0.392, 0.085),
                toe_length=0.145,
                toe_width=0.098,
                hoof_height=0.092,
                material=hoof_mat,
                dewclaw_scale=0.38,
            )

        # Hind leg: muscular thigh -> stifle -> gaskin -> angular backward hock -> metatarsus -> hoof
        hind_hip = (x, 0.535, 0.98)
        with rig.joint(f"Hind{label}", hind_hip):
            leg = SculptVolume(f"OxHindLeg{label}", hide_mat)
            leg.tube(
                [
                    (x, 0.535, 1.02, 0.152, 0.170),
                    (x, 0.475, 0.75, 0.120, 0.142),
                    (x, 0.635, 0.48, 0.072, 0.086),
                    (x, 0.615, 0.21, 0.052, 0.058),
                    (x, 0.612, 0.15, 0.056, 0.060),
                    (x, 0.568, 0.075, 0.049, 0.054),
                ],
                sides=14,
                subdiv=3,
            )
            leg.ellipsoid((x, 0.672, 0.505), (0.044, 0.058, 0.060), rot_deg=(-22, 0, 0))
            leg.build(voxel_size=0.011, smooth_iters=5, target_tris=560)
            build_cloven_hoof(
                f"OxHindHoof{label}",
                ankle_pos=(x, 0.565, 0.085),
                toe_length=0.145,
                toe_width=0.096,
                hoof_height=0.092,
                material=hoof_mat,
                dewclaw_scale=0.38,
            )

    # ── 4. Draped Bovine Tail & Textured Hair Switch (TailPivot) ─────────────
    with rig.joint("TailPivot", (0.0, 0.695, 1.200)):
        tail_bm = make_spline_tube_bm(
            [
                (0.0,   0.675, 1.200, 0.050, 0.050),
                (0.0,   0.775, 1.145, 0.034, 0.034),
                (0.012, 0.825, 0.945, 0.024, 0.024),
                (0.022, 0.835, 0.705, 0.019, 0.019),
                (0.030, 0.830, 0.495, 0.017, 0.017),
            ],
            sides=10,
            subdiv=3,
        )
        link_mesh_object("OxTailDock", tail_bm, hide_mat, smooth=True)

        sw = SculptVolume("OxTailSwitch", switch_mat)
        sw.tube(
            [
                (0.030, 0.830, 0.505, 0.021, 0.021),
                (0.036, 0.832, 0.425, 0.046, 0.044),
                (0.042, 0.834, 0.345, 0.036, 0.034),
                (0.046, 0.832, 0.275, 0.012, 0.012),
            ],
            sides=12,
            subdiv=3,
        )
        for k in range(5):
            ang = k * math.tau / 5.0
            ox = 0.038 + math.cos(ang) * 0.028
            oy = 0.833 + math.sin(ang) * 0.026
            sw.capsule((ox * 0.9 + 0.004, oy, 0.46), (ox, oy, 0.31), 0.017, 0.010, segs=8, rings=3)
        sw.build(voxel_size=0.008, smooth_iters=4, target_tris=260)

    rig.export(tex_size=512)


if __name__ == "__main__":
    build_ox()
