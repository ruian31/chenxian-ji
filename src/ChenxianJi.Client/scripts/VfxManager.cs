using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public sealed partial class VfxManager : Node3D
{
    private sealed class AnimatedEffect
    {
        public required Node3D Root;
        public float Age;
        public float Lifetime;
        public required Action<float, float> Tick; // (progress 0..1, ageSec)
    }

    private sealed class SparkParticle
    {
        public required MeshInstance3D Mesh;
        public Vector3 Velocity;
        public float Age;
        public float Lifetime;
        public float Gravity;
        public float BaseScale;
    }

    // Cached shaders & procedural geometries (built once, zero per-spawn allocations!)
    private static Shader? _strokeShader;
    private static Shader? _inkShader;
    private static Shader? _radialShader;
    private static Shader? _sigilShader;
    private static Shader? _execShader;

    private static ArrayMesh[]? _slashComboMain;
    private static ArrayMesh[]? _slashComboRim;
    private static ArrayMesh[]? _spiralRibbons;
    private static ArrayMesh? _iceCrystalMesh;
    private static ArrayMesh? _spiritSwordMesh;
    private static ArrayMesh? _bellBodyMesh;
    private static ArrayMesh? _sparkDiamondMesh;
    private static ArrayMesh? _spiderWebMesh;
    private static PlaneMesh? _unitQuad;

    private readonly List<AnimatedEffect> _effects = [];
    private readonly List<SparkParticle> _sparks = [];
    private readonly Random _rng = new();
    private SystemFont _font = WorldBuilder.CreateCjkFont();

    public void SetFont(SystemFont font) => _font = font;

    private static void EnsureAssets()
    {
        if (_strokeShader is not null) return;
        _strokeShader = GD.Load<Shader>("res://assets/shaders/vfx_stroke.gdshader");
        _inkShader = GD.Load<Shader>("res://assets/shaders/vfx_ink_stroke.gdshader");
        _radialShader = GD.Load<Shader>("res://assets/shaders/vfx_radial.gdshader");
        _sigilShader = GD.Load<Shader>("res://assets/shaders/vfx_sigil.gdshader");
        _execShader = GD.Load<Shader>("res://assets/shaders/vfx_execution.gdshader");

        _slashComboMain = [BuildSlashRibbon(1, false), BuildSlashRibbon(2, false), BuildSlashRibbon(3, false)];
        _slashComboRim = [BuildSlashRibbon(1, true), BuildSlashRibbon(2, true), BuildSlashRibbon(3, true)];
        _spiralRibbons = [BuildSpiralRibbon(0), BuildSpiralRibbon(1), BuildSpiralRibbon(2)];
        _iceCrystalMesh = BuildIceCrystalMesh();
        _spiritSwordMesh = BuildSpiritSwordMesh();
        _bellBodyMesh = BuildBellMesh();
        _sparkDiamondMesh = BuildSparkDiamondMesh();
        _spiderWebMesh = BuildSpiderWebMesh();
        _unitQuad = new PlaneMesh { Size = new Vector2(2f, 2f) };
    }

    public void Spawn(CombatEffectEvent ev)
    {
        EnsureAssets();

        var color = !string.IsNullOrEmpty(ev.ColorHex)
            ? Color.FromHtml(ev.ColorHex)
            : ev.Element switch
            {
                ElementType.Frost => new Color(0.45f, 0.88f, 1.0f),
                ElementType.Fire => new Color(1.0f, 0.48f, 0.20f),
                ElementType.Thunder => new Color(0.74f, 0.62f, 1.0f),
                _ => new Color(0.96f, 0.88f, 0.62f),
            };

        var pos = new Vector3(ev.X, 0.06f, ev.Z);
        var yaw = MathF.Atan2(ev.DirX, ev.DirZ);

        if (ev.Tag.StartsWith("beast:"))
        {
            SpawnBeastSkill(ev.Tag[6..], pos, yaw, MathF.Max(1.6f, ev.Radius), color);
        }
        else if (ev.Tag.StartsWith("reaction:"))
        {
            SpawnReaction(ev.Tag[9..], pos, MathF.Max(2.8f, ev.Radius));
        }
        else if (ev.Tag is "bell" or "parry" or "execution" or "poise_break")
        {
            SpawnBellOrExecution(ev.Tag, pos, yaw, MathF.Max(3.0f, ev.Radius));
        }
        else if (ev.Tag is "swords" or "sword_rain")
        {
            SpawnMyriadSwords(pos, ev.Tag == "sword_rain", color);
        }
        else if (ev.Tag == "shadow")
        {
            SpawnThunderBolt(pos, new Color(0.68f, 0.84f, 1.0f), 2.8f, bolts: 2);
        }
        else if (ev.Tag == "dash")
        {
            SpawnDashTrail(pos, yaw, color);
        }
        else if (ev.Kind == ActionKind.SwordSlash)
        {
            var isCounter = ev.Tag == "slash:counter";
            var combo = ev.Tag == "slash:2" ? 2 : (ev.Tag == "slash:3" || isCounter) ? 3 : 1;
            var slashColor = isCounter ? new Color(1.0f, 0.90f, 0.54f) : color;
            SpawnSwordSlash(pos, yaw, combo, isCounter, slashColor);
        }
        else if (ev.Kind == ActionKind.CastSpell && ev.Tag != "hit")
        {
            if (ev.Element == ElementType.Fire) SpawnFireTornado(pos, MathF.Max(2.8f, ev.Radius));
            else if (ev.Element == ElementType.Thunder) SpawnThunderBolt(pos, color, MathF.Max(2.8f, ev.Radius), bolts: 2);
            else SpawnFrostNova(pos, MathF.Max(3.2f, ev.Radius));
        }
        else if (ev.Tag == "hit")
        {
            SpawnHitImpact(pos + new Vector3(0, 0.85f, 0), color, 10);
        }
        else if (ev.Tag == "portal")
        {
            SpawnSigilPulse(pos, new Color(0.55f, 0.90f, 1.0f), 3.4f, 0.72f);
            SpawnSparks(pos + new Vector3(0, 0.4f, 0), new Color(0.70f, 0.95f, 1.0f), 14, 2.8f, 1.2f);
        }
        else if (!ev.Tag.StartsWith("windup:"))
        {
            SpawnSigilPulse(pos, color, 2.0f, 0.45f);
        }

        if (!string.IsNullOrWhiteSpace(ev.Label))
        {
            SpawnFloatingLabel(ev.X, ev.Z, ev.Label, color);
        }
    }

    /// <summary>Spawns a showcase combo of signature skills around a center point for visual inspection.</summary>
    public void SpawnSkillShowcase(Vector3 center)
    {
        EnsureAssets();
        SpawnSwordSlash(center + new Vector3(0f, 0.06f, 0.4f), 0.35f, 3, true, new Color(0.55f, 0.92f, 1.0f));
        SpawnFrostNova(center + new Vector3(-3.8f, 0.06f, -1.5f), 3.2f);
        SpawnFireTornado(center + new Vector3(3.6f, 0.06f, -1.6f), 2.9f);
        SpawnThunderBolt(center + new Vector3(0.0f, 0.06f, -4.6f), new Color(0.76f, 0.62f, 1.0f), 3.0f, bolts: 3);
        SpawnBellOrExecution("bell", center + new Vector3(-3.6f, 0.06f, 2.4f), 0f, 3.8f);
        SpawnMyriadSwords(center + new Vector3(3.4f, 0.06f, 2.2f), true, new Color(0.55f, 0.94f, 1.0f));
    }

    // ── 1. 水墨剑气三连斩 (3-layer curved sweeping crescent ribbon) ─────────
    private void SpawnSwordSlash(Vector3 pos, float yaw, int combo, bool isCounter, Color color)
    {
        var root = new Node3D { Position = pos, Rotation = new Vector3(0, yaw, 0) };
        AddChild(root);

        var idx = Math.Clamp(combo - 1, 0, 2);
        var scale = isCounter ? 1.22f : combo == 3 ? 1.10f : 0.95f;
        root.Scale = Vector3.One * scale;

        var inkMat = MakeStrokeMat(_inkShader!, color, mode: 0);
        var mainMat = MakeStrokeMat(_strokeShader!, color, mode: 1);
        var rimMat = MakeStrokeMat(_strokeShader!, color.Lightened(0.28f), mode: 1);

        var inkMesh = new MeshInstance3D { Mesh = _slashComboMain![idx], MaterialOverride = inkMat, Position = new Vector3(0, -0.04f, 0) };
        var mainMesh = new MeshInstance3D { Mesh = _slashComboMain[idx], MaterialOverride = mainMat };
        var rimMesh = new MeshInstance3D { Mesh = _slashComboRim![idx], MaterialOverride = rimMat, Position = new Vector3(0, 0.08f, 0) };
        root.AddChild(inkMesh);
        root.AddChild(mainMesh);
        root.AddChild(rimMesh);

        SpawnSparks(pos + new Vector3(MathF.Sin(yaw) * 1.4f, 0.75f, MathF.Cos(yaw) * 1.4f), color, isCounter ? 18 : 10, 3.8f, 2.6f);

        var life = isCounter ? 0.42f : combo == 3 ? 0.36f : 0.28f;
        AddAnimated(root, life, (p, age) =>
        {
            var head = Math.Clamp(p * 2.15f, 0.05f, 1.15f);
            var fade = p < 0.22f ? p / 0.22f : 1f - Math.Clamp((p - 0.30f) / 0.70f, 0f, 1f);
            inkMat.SetShaderParameter("clock", age);
            inkMat.SetShaderParameter("head", head);
            inkMat.SetShaderParameter("alpha", fade * 0.76f);
            mainMat.SetShaderParameter("clock", age);
            mainMat.SetShaderParameter("head", head);
            mainMat.SetShaderParameter("alpha", fade * 0.96f);
            rimMat.SetShaderParameter("clock", age * 1.2f);
            rimMat.SetShaderParameter("head", MathF.Min(1.15f, head + 0.08f));
            rimMat.SetShaderParameter("alpha", fade * 0.82f);
            root.Scale = Vector3.One * (scale * (0.94f + p * 0.14f));
        });
    }

    // ── 2. 寒魄新星 (Frost cracks + erupting faceted hexagonal ice crystals) ─
    private void SpawnFrostNova(Vector3 pos, float radius)
    {
        var frostCol = new Color(0.50f, 0.90f, 1.0f);
        var root = new Node3D { Position = pos };
        AddChild(root);

        var radialMat = MakeRadialMat(frostCol, mode: 0);
        var ground = new MeshInstance3D
        {
            Position = new Vector3(0, 0.04f, 0),
            Mesh = _unitQuad,
            Scale = Vector3.One * radius,
            MaterialOverride = radialMat,
        };
        root.AddChild(ground);

        var crystalMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Roughness = 0.22f,
            Metallic = 0.14f,
            EmissionEnabled = true,
            Emission = new Color(0.32f, 0.76f, 0.98f),
            EmissionEnergyMultiplier = 0.72f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            AlbedoColor = new Color(1f, 1f, 1f, 0.92f),
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };

        var shards = new List<(MeshInstance3D Mesh, Vector3 Dir, float TargetScale, float Delay)>();
        for (int i = 0; i < 8; i++)
        {
            var ang = i * MathF.Tau / 8f + (i % 2) * 0.16f;
            var dist = 0.55f + (i % 3) * 0.52f;
            var s = new MeshInstance3D
            {
                Mesh = _iceCrystalMesh,
                MaterialOverride = crystalMat,
                Position = new Vector3(MathF.Cos(ang) * dist, -0.3f, MathF.Sin(ang) * dist),
                Rotation = new Vector3(MathF.Sin(ang) * 0.34f, ang, -MathF.Cos(ang) * 0.34f),
                Scale = Vector3.One * 0.05f,
            };
            root.AddChild(s);
            shards.Add((s, new Vector3(MathF.Cos(ang), 0f, MathF.Sin(ang)), 0.75f + (i % 3) * 0.28f, (i % 4) * 0.04f));
        }

        SpawnSparks(pos + new Vector3(0, 0.6f, 0), new Color(0.74f, 0.96f, 1.0f), 18, 4.2f, 3.2f);

        AddAnimated(root, 0.95f, (p, age) =>
        {
            var grow = 1f - MathF.Pow(1f - Math.Clamp(p * 1.8f, 0f, 1f), 2f);
            var fade = p < 0.15f ? p / 0.15f : 1f - Math.Clamp((p - 0.58f) / 0.42f, 0f, 1f);
            radialMat.SetShaderParameter("clock", age);
            radialMat.SetShaderParameter("progress", 0.18f + grow * 0.80f);
            radialMat.SetShaderParameter("alpha", fade * 0.95f);
            crystalMat.AlbedoColor = new Color(1f, 1f, 1f, Math.Clamp(fade * 0.94f, 0f, 1f));

            foreach (var (mesh, dir, ts, delay) in shards)
            {
                var lp = Math.Clamp((p - delay) / 0.28f, 0f, 1f);
                var pop = 1f - MathF.Pow(1f - lp, 3f);
                mesh.Position = new Vector3(mesh.Position.X, -0.25f + pop * 0.35f, mesh.Position.Z);
                mesh.Scale = new Vector3(ts * 0.58f, ts * (0.3f + pop * 1.15f), ts * 0.58f);
            }
        });
    }

    // ── 3. 离火龙卷 (3 intertwined helical swirling flame ribbons) ──────────
    private void SpawnFireTornado(Vector3 pos, float radius)
    {
        var fireCol = new Color(1.0f, 0.42f, 0.16f);
        var root = new Node3D { Position = pos };
        AddChild(root);

        var radialMat = MakeRadialMat(fireCol, mode: 1);
        root.AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, 0.04f, 0),
            Mesh = _unitQuad,
            Scale = Vector3.One * (radius * 0.92f),
            MaterialOverride = radialMat,
        });

        var spiralMats = new ShaderMaterial[3];
        var spiralRoot = new Node3D();
        root.AddChild(spiralRoot);
        for (int i = 0; i < 3; i++)
        {
            var col = i == 0 ? new Color(1.0f, 0.58f, 0.22f) : i == 1 ? new Color(1.0f, 0.36f, 0.14f) : new Color(1.0f, 0.74f, 0.28f);
            spiralMats[i] = MakeStrokeMat(_strokeShader!, col, mode: 2);
            spiralRoot.AddChild(new MeshInstance3D
            {
                Mesh = _spiralRibbons![i],
                MaterialOverride = spiralMats[i],
                Scale = new Vector3(0.92f, 1.05f, 0.92f),
            });
        }

        SpawnSparks(pos + new Vector3(0, 0.5f, 0), new Color(1.0f, 0.68f, 0.26f), 22, 3.4f, 0.8f);

        AddAnimated(root, 0.92f, (p, age) =>
        {
            var fade = p < 0.14f ? p / 0.14f : 1f - Math.Clamp((p - 0.60f) / 0.40f, 0f, 1f);
            var head = Math.Clamp(p * 2.4f, 0.1f, 1.15f);
            radialMat.SetShaderParameter("clock", age * 1.4f);
            radialMat.SetShaderParameter("progress", 0.25f + Math.Clamp(p * 1.5f, 0f, 0.72f));
            radialMat.SetShaderParameter("alpha", fade * 0.92f);

            spiralRoot.Rotation = new Vector3(0, age * 6.8f, 0);
            spiralRoot.Scale = new Vector3(0.75f + p * 0.48f, 0.82f + p * 0.38f, 0.75f + p * 0.48f);
            for (int i = 0; i < 3; i++)
            {
                spiralMats[i].SetShaderParameter("clock", age * (1.2f + i * 0.25f));
                spiralMats[i].SetShaderParameter("head", head);
                spiralMats[i].SetShaderParameter("alpha", fade * (i == 0 ? 0.96f : 0.78f));
            }
        });
    }

    // ── 4. 惊雷剑气 (Jagged branching 3D sky lightning bolts + ground arcs) ─
    private void SpawnThunderBolt(Vector3 pos, Color color, float radius, int bolts = 2)
    {
        var root = new Node3D { Position = pos };
        AddChild(root);

        var radialMat = MakeRadialMat(color, mode: 2);
        root.AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, 0.05f, 0),
            Mesh = _unitQuad,
            Scale = Vector3.One * radius,
            MaterialOverride = radialMat,
        });

        var coreMat = MakeAdditiveBasic(new Color(0.96f, 0.94f, 1.0f), 0.95f);
        var auraMat = MakeAdditiveBasic(color, 0.52f);
        for (int b = 0; b < bolts; b++)
        {
            var ox = (b - (bolts - 1) * 0.5f) * 0.55f;
            var oz = (b % 2 == 0 ? 0.2f : -0.25f);
            var boltCore = BuildLightningMesh(new Vector3(ox, 7.2f, oz), new Vector3(ox * 0.35f, 0.05f, oz * 0.35f), 0.085f, _rng);
            var boltAura = BuildLightningMesh(new Vector3(ox, 7.2f, oz), new Vector3(ox * 0.35f, 0.05f, oz * 0.35f), 0.22f, _rng);
            root.AddChild(new MeshInstance3D { Mesh = boltCore, MaterialOverride = coreMat });
            root.AddChild(new MeshInstance3D { Mesh = boltAura, MaterialOverride = auraMat });
        }

        SpawnSparks(pos + new Vector3(0, 0.5f, 0), color.Lightened(0.25f), 18, 4.6f, 3.0f);

        AddAnimated(root, 0.58f, (p, age) =>
        {
            var flash = p < 0.10f ? 1f : (1f - Math.Clamp((p - 0.10f) / 0.65f, 0f, 1f)) * (0.78f + 0.22f * MathF.Sin(age * 78f));
            coreMat.AlbedoColor = new Color(0.96f, 0.95f, 1.0f, Math.Clamp(flash, 0f, 1f));
            auraMat.AlbedoColor = new Color(color.R, color.G, color.B, Math.Clamp(flash * 0.58f, 0f, 1f));
            radialMat.SetShaderParameter("clock", age * 1.5f);
            radialMat.SetShaderParameter("progress", 0.22f + Math.Clamp(p * 1.8f, 0f, 0.76f));
            radialMat.SetShaderParameter("alpha", Math.Clamp((1f - p) * 1.15f, 0f, 0.95f));
        });
    }

    // ── 5. 镇魂铃 / 精准弹反 / 镇魂处决 (3D Golden Bell + Bagua Rune Seal) ───
    private void SpawnBellOrExecution(string kind, Vector3 pos, float yaw, float radius)
    {
        var gold = new Color(1.0f, 0.84f, 0.44f);
        var root = new Node3D { Position = pos };
        AddChild(root);

        var sigilMat = MakeSigilMat(gold);
        var sigil = new MeshInstance3D
        {
            Position = new Vector3(0, 0.06f, 0),
            Mesh = _unitQuad,
            Scale = Vector3.One * 0.5f,
            MaterialOverride = sigilMat,
        };
        root.AddChild(sigil);

        // 3D Sculpted Golden-Brass Bell hovering and pulsing!
        var bellMat = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.86f, 0.66f, 0.30f, 0.94f),
            Metallic = 0.72f,
            Roughness = 0.26f,
            EmissionEnabled = true,
            Emission = new Color(0.88f, 0.56f, 0.16f),
            EmissionEnergyMultiplier = 0.45f,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        var bellNode = new MeshInstance3D
        {
            Position = new Vector3(0, 2.35f, 0),
            Mesh = _bellBodyMesh,
            MaterialOverride = bellMat,
            Scale = Vector3.One * (kind == "execution" ? 1.45f : 1.15f),
        };
        root.AddChild(bellNode);

        // On execution / parry, slice downward with calligraphic ink-and-gold slash!
        ShaderMaterial? execMat = null;
        if (kind is "execution" or "parry")
        {
            execMat = new ShaderMaterial { Shader = _execShader };
            execMat.SetShaderParameter("tint", kind == "execution" ? new Color(1.0f, 0.72f, 0.34f) : new Color(1.0f, 0.92f, 0.56f));
            var slashQuad = new MeshInstance3D
            {
                Position = new Vector3(0, 2.15f, 0),
                Rotation = new Vector3(0, yaw, 0.14f),
                Mesh = new QuadMesh { Size = new Vector2(1.9f, 4.6f) },
                MaterialOverride = execMat,
            };
            root.AddChild(slashQuad);
        }

        SpawnSparks(pos + new Vector3(0, 1.1f, 0), gold.Lightened(0.2f), kind == "execution" ? 28 : 18, 4.4f, 2.0f);

        AddAnimated(root, kind == "execution" ? 0.95f : 0.76f, (p, age) =>
        {
            var grow = 1f - MathF.Pow(1f - Math.Clamp(p * 1.8f, 0f, 1f), 2f);
            var fade = p < 0.14f ? p / 0.14f : 1f - Math.Clamp((p - 0.56f) / 0.44f, 0f, 1f);
            sigil.Scale = Vector3.One * (radius * (0.42f + grow * 0.65f));
            sigil.Rotation = new Vector3(0, age * 0.9f, 0);
            sigilMat.SetShaderParameter("clock", age);
            sigilMat.SetShaderParameter("head", Math.Clamp(p * 2.8f, 0.1f, 1.1f));
            sigilMat.SetShaderParameter("alpha", fade * 0.95f);

            bellNode.Position = new Vector3(0, 2.55f - grow * 0.65f, 0);
            bellNode.Rotation = new Vector3(MathF.Sin(age * 24f) * 0.18f * (1f - p), age * 1.4f, 0);
            bellMat.AlbedoColor = new Color(0.92f, 0.74f, 0.36f, Math.Clamp(fade * 0.92f, 0f, 1f));

            if (execMat is not null)
            {
                execMat.SetShaderParameter("clock", age);
                execMat.SetShaderParameter("head", Math.Clamp(p * 2.6f, 0.05f, 1.15f));
                execMat.SetShaderParameter("alpha", fade);
            }
        });
    }

    // ── 6. 万剑归宗 (Faceted 3D Spirit Swords plunging into golden rune seal) ─
    private void SpawnMyriadSwords(Vector3 pos, bool isRainBlade, Color color)
    {
        var gold = new Color(1.0f, 0.86f, 0.46f);
        var root = new Node3D { Position = pos };
        AddChild(root);

        var sigilMat = MakeSigilMat(isRainBlade ? new Color(0.68f, 0.94f, 1.0f) : gold);
        var sigil = new MeshInstance3D
        {
            Position = new Vector3(0, 0.05f, 0),
            Mesh = _unitQuad,
            Scale = Vector3.One * (isRainBlade ? 1.85f : 2.8f),
            MaterialOverride = sigilMat,
        };
        root.AddChild(sigil);

        var swordMat = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };

        var count = isRainBlade ? 4 : 6;
        var blades = new List<(MeshInstance3D Mesh, Vector3 TargetPos, float Delay)>();
        for (int i = 0; i < count; i++)
        {
            var ang = i * MathF.Tau / count + 0.3f;
            var r = isRainBlade ? 0.55f + (i % 2) * 0.35f : 1.35f + (i % 2) * 0.45f;
            var tx = MathF.Cos(ang) * r;
            var tz = MathF.Sin(ang) * r;
            var sw = new MeshInstance3D
            {
                Mesh = _spiritSwordMesh,
                MaterialOverride = swordMat,
                Position = new Vector3(tx, 5.4f, tz),
                // Flip sword so tip (+Y in mesh) points straight DOWN (-Y) into the ground!
                Rotation = new Vector3(MathF.PI, ang, (i % 2 == 0 ? 0.09f : -0.09f)),
                Scale = Vector3.One * 0.88f,
            };
            root.AddChild(sw);
            blades.Add((sw, new Vector3(tx, 0.95f, tz), i * 0.055f));
        }

        SpawnSparks(pos + new Vector3(0, 0.5f, 0), new Color(0.76f, 0.96f, 1.0f), 16, 4.0f, 2.5f);

        AddAnimated(root, 0.85f, (p, age) =>
        {
            var fade = p < 0.14f ? p / 0.14f : 1f - Math.Clamp((p - 0.62f) / 0.38f, 0f, 1f);
            sigil.Rotation = new Vector3(0, -age * 1.4f, 0);
            sigilMat.SetShaderParameter("clock", age);
            sigilMat.SetShaderParameter("head", Math.Clamp(p * 3.0f, 0.1f, 1.1f));
            sigilMat.SetShaderParameter("alpha", fade * 0.92f);
            swordMat.AlbedoColor = new Color(1f, 1f, 1f, Math.Clamp(fade, 0f, 1f));

            foreach (var (sw, target, delay) in blades)
            {
                var lp = Math.Clamp((p - delay) / 0.26f, 0f, 1f);
                var plunge = lp * lp * lp;
                sw.Position = new Vector3(target.X, Mathf.Lerp(5.4f, target.Y, plunge), target.Z);
            }
        });
    }

    // ── 7. 三大元素反应 (雪烬爆破 / 寒雷碎甲 / 业火天劫) ────────────────────
    private void SpawnReaction(string kind, Vector3 pos, float radius)
    {
        var (col, mode) = kind switch
        {
            "steam" => (new Color(1.0f, 0.72f, 0.48f), 3),
            "shatter" => (new Color(0.58f, 0.90f, 1.0f), 4),
            _ => (new Color(1.0f, 0.56f, 0.36f), 5),
        };

        var root = new Node3D { Position = pos };
        AddChild(root);

        var radialMat = MakeRadialMat(col, mode);
        root.AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, 0.06f, 0),
            Mesh = _unitQuad,
            Scale = Vector3.One * radius,
            MaterialOverride = radialMat,
        });

        if (kind == "judgment")
        {
            SpawnThunderBolt(pos, new Color(1.0f, 0.64f, 0.44f), radius * 0.85f, bolts: 3);
        }
        else if (kind == "shatter")
        {
            SpawnFrostNova(pos, radius * 0.85f);
        }

        SpawnSparks(pos + new Vector3(0, 0.6f, 0), col.Lightened(0.25f), 24, 5.2f, 2.2f);

        AddAnimated(root, 0.88f, (p, age) =>
        {
            var grow = 1f - MathF.Pow(1f - Math.Clamp(p * 1.6f, 0f, 1f), 2f);
            var fade = p < 0.14f ? p / 0.14f : 1f - Math.Clamp((p - 0.54f) / 0.46f, 0f, 1f);
            radialMat.SetShaderParameter("clock", age * 1.3f);
            radialMat.SetShaderParameter("progress", 0.14f + grow * 0.84f);
            radialMat.SetShaderParameter("alpha", fade * 0.95f);
        });
    }

    // ── 8. 17 种妖兽专属招式特效 ────────────────────────────────────────────
    private void SpawnBeastSkill(string species, Vector3 pos, float yaw, float reach, Color color)
    {
        var root = new Node3D { Position = pos, Rotation = new Vector3(0, yaw, 0) };
        AddChild(root);

        if (species == "dragon")
        {
            // Crackling 3-bolt horizontal lightning breath!
            var coreMat = MakeAdditiveBasic(new Color(0.92f, 0.96f, 1.0f), 0.95f);
            var auraMat = MakeAdditiveBasic(color, 0.62f);
            for (int i = -1; i <= 1; i++)
            {
                var start = new Vector3(i * 0.16f, 0.95f, 0.2f);
                var end = new Vector3(i * 0.52f, 0.42f, reach * 1.05f);
                root.AddChild(new MeshInstance3D { Mesh = BuildLightningMesh(start, end, 0.065f, _rng), MaterialOverride = coreMat });
                root.AddChild(new MeshInstance3D { Mesh = BuildLightningMesh(start, end, 0.18f, _rng), MaterialOverride = auraMat });
            }
            SpawnSparks(pos + new Vector3(MathF.Sin(yaw) * 1.4f, 0.8f, MathF.Cos(yaw) * 1.4f), color, 20, 4.4f, 2.2f);
            AddAnimated(root, 0.62f, (p, age) =>
            {
                var f = (1f - p) * (0.75f + 0.25f * MathF.Sin(age * 64f));
                coreMat.AlbedoColor = new Color(0.92f, 0.96f, 1.0f, Math.Clamp(f, 0f, 1f));
                auraMat.AlbedoColor = new Color(color.R, color.G, color.B, Math.Clamp(f * 0.62f, 0f, 1f));
            });
            return;
        }

        if (species == "lion")
        {
            // Blazing lion flame breath ribbon + fiery heat ground ring!
            var flameMat = MakeStrokeMat(_strokeShader!, new Color(1.0f, 0.44f, 0.16f), mode: 2);
            var radialMat = MakeRadialMat(new Color(1.0f, 0.48f, 0.18f), mode: 1);
            root.AddChild(new MeshInstance3D { Mesh = _slashComboMain![2], MaterialOverride = flameMat, Scale = new Vector3(0.85f, 0.9f, 0.95f) });
            root.AddChild(new MeshInstance3D { Position = new Vector3(0, 0.04f, 0.9f), Mesh = _unitQuad, Scale = Vector3.One * (reach * 0.85f), MaterialOverride = radialMat });
            SpawnSparks(pos + new Vector3(MathF.Sin(yaw) * 1.2f, 0.8f, MathF.Cos(yaw) * 1.2f), new Color(1.0f, 0.72f, 0.26f), 22, 4.5f, 1.4f);
            AddAnimated(root, 0.65f, (p, age) =>
            {
                var fade = p < 0.16f ? p / 0.16f : 1f - Math.Clamp((p - 0.45f) / 0.55f, 0f, 1f);
                flameMat.SetShaderParameter("clock", age * 1.6f);
                flameMat.SetShaderParameter("head", Math.Clamp(p * 2.4f, 0.1f, 1.15f));
                flameMat.SetShaderParameter("alpha", fade * 0.95f);
                radialMat.SetShaderParameter("clock", age * 1.4f);
                radialMat.SetShaderParameter("progress", 0.22f + p * 0.75f);
                radialMat.SetShaderParameter("alpha", fade * 0.85f);
            });
            return;
        }

        if (species == "spider")
        {
            var webMat = MakeAdditiveBasic(color, 0.85f);
            var web = new MeshInstance3D
            {
                Position = new Vector3(0, 0.06f, 0.4f),
                Mesh = _spiderWebMesh,
                MaterialOverride = webMat,
                Scale = Vector3.One * (reach * 0.95f),
            };
            root.AddChild(web);
            SpawnSparks(pos + new Vector3(0, 0.35f, 0), color, 14, 2.8f, 2.2f);
            AddAnimated(root, 0.95f, (p, _) =>
            {
                var fade = p < 0.15f ? p / 0.15f : 1f - Math.Clamp((p - 0.55f) / 0.45f, 0f, 1f);
                web.Scale = Vector3.One * (reach * (0.55f + MathF.Min(1f, p * 2.2f) * 0.50f));
                webMat.AlbedoColor = new Color(color.R, color.G, color.B, Math.Clamp(fade * 0.88f, 0f, 1f));
            });
            return;
        }

        if (species is "elephant" or "bear" or "ox")
        {
            // Seismic fractured earth shockwave
            var radialMat = MakeRadialMat(color, mode: 4);
            root.AddChild(new MeshInstance3D { Position = new Vector3(0, 0.05f, 0.3f), Mesh = _unitQuad, Scale = Vector3.One * (reach * 1.15f), MaterialOverride = radialMat });
            SpawnSparks(pos + new Vector3(0, 0.3f, 0), color, 20, 4.4f, 4.8f);
            AddAnimated(root, 0.68f, (p, age) =>
            {
                var grow = 1f - MathF.Pow(1f - Math.Clamp(p * 1.7f, 0f, 1f), 2f);
                var fade = p < 0.14f ? p / 0.14f : 1f - Math.Clamp((p - 0.48f) / 0.52f, 0f, 1f);
                radialMat.SetShaderParameter("clock", age);
                radialMat.SetShaderParameter("progress", 0.15f + grow * 0.84f);
                radialMat.SetShaderParameter("alpha", fade * 0.90f);
            });
            return;
        }

        // Curved elemental crescent slash ribbon for crab, crocodile, deer, crane, tiger, wolf, boar, pangolin, python, bat, lizard
        var ribbonIdx = species is "crocodile" or "deer" or "crane" ? 2 : 0;
        var strokeMat = MakeStrokeMat(_strokeShader!, color, mode: species == "lizard" ? 2 : 1);
        var ribbon = new MeshInstance3D
        {
            Mesh = _slashComboMain![ribbonIdx],
            MaterialOverride = strokeMat,
            Scale = Vector3.One * Math.Clamp(reach * 0.36f, 0.65f, 1.15f),
        };
        root.AddChild(ribbon);
        SpawnSparks(pos + new Vector3(MathF.Sin(yaw) * 0.9f, 0.55f, MathF.Cos(yaw) * 0.9f), color, 14, 3.6f, 2.8f);
        AddAnimated(root, 0.44f, (p, age) =>
        {
            var fade = p < 0.20f ? p / 0.20f : 1f - Math.Clamp((p - 0.36f) / 0.64f, 0f, 1f);
            strokeMat.SetShaderParameter("clock", age * 1.3f);
            strokeMat.SetShaderParameter("head", Math.Clamp(p * 2.2f, 0.08f, 1.15f));
            strokeMat.SetShaderParameter("alpha", fade * 0.92f);
            if (species == "crane") ribbon.Position = new Vector3(0, 0.15f, p * 1.45f);
        });
    }

    private void SpawnDashTrail(Vector3 pos, float yaw, Color color)
    {
        SpawnSigilPulse(pos, color, 1.55f, 0.34f);
        SpawnSparks(pos + new Vector3(0, 0.65f, 0), color.Lightened(0.2f), 10, 3.0f, 1.8f);
    }

    private void SpawnHitImpact(Vector3 pos, Color color, int sparkCount)
    {
        var root = new Node3D { Position = pos };
        AddChild(root);
        var flashMat = MakeAdditiveBasic(color.Lightened(0.35f), 0.90f);
        var crossA = new MeshInstance3D { Mesh = _sparkDiamondMesh, MaterialOverride = flashMat, Scale = new Vector3(0.18f, 0.95f, 0.18f), Rotation = new Vector3(0, 0, 0.65f) };
        var crossB = new MeshInstance3D { Mesh = _sparkDiamondMesh, MaterialOverride = flashMat, Scale = new Vector3(0.14f, 0.72f, 0.14f), Rotation = new Vector3(0.55f, 0, -0.72f) };
        root.AddChild(crossA);
        root.AddChild(crossB);
        SpawnSparks(pos, color, sparkCount, 4.2f, 3.6f);
        AddAnimated(root, 0.22f, (p, _) =>
        {
            var s = 0.65f + p * 1.25f;
            root.Scale = Vector3.One * s;
            flashMat.AlbedoColor = new Color(color.R + 0.3f, color.G + 0.3f, color.B + 0.3f, Math.Clamp((1f - p) * 0.95f, 0f, 1f));
        });
    }

    private void SpawnSigilPulse(Vector3 pos, Color color, float radius, float life)
    {
        var root = new Node3D { Position = pos };
        AddChild(root);
        var mat = MakeSigilMat(color);
        var quad = new MeshInstance3D { Position = new Vector3(0, 0.05f, 0), Mesh = _unitQuad, Scale = Vector3.One * radius, MaterialOverride = mat };
        root.AddChild(quad);
        AddAnimated(root, life, (p, age) =>
        {
            var fade = p < 0.18f ? p / 0.18f : 1f - Math.Clamp((p - 0.50f) / 0.50f, 0f, 1f);
            quad.Rotation = new Vector3(0, age * 1.6f, 0);
            quad.Scale = Vector3.One * (radius * (0.65f + p * 0.50f));
            mat.SetShaderParameter("clock", age);
            mat.SetShaderParameter("head", Math.Clamp(p * 3.0f, 0.15f, 1.1f));
            mat.SetShaderParameter("alpha", fade * 0.90f);
        });
    }

    private void SpawnSparks(Vector3 origin, Color color, int count, float speed, float gravity)
    {
        if (_sparks.Count > 180) return;
        var mat = MakeAdditiveBasic(color.Lightened(0.22f), 0.92f);
        for (int i = 0; i < count; i++)
        {
            var ang = (float)(_rng.NextDouble() * Math.PI * 2.0);
            var spd = speed * (0.35f + (float)_rng.NextDouble() * 0.85f);
            var vy = speed * (0.35f + (float)_rng.NextDouble() * 0.75f);
            var sc = 0.065f + (float)_rng.NextDouble() * 0.095f;
            var mesh = new MeshInstance3D
            {
                Mesh = _sparkDiamondMesh,
                MaterialOverride = mat,
                Position = origin + new Vector3(((float)_rng.NextDouble() - 0.5f) * 0.35f, ((float)_rng.NextDouble() - 0.5f) * 0.25f, ((float)_rng.NextDouble() - 0.5f) * 0.35f),
                Rotation = new Vector3((float)_rng.NextDouble() * 3f, ang, (float)_rng.NextDouble() * 3f),
                Scale = new Vector3(sc * 0.65f, sc * 1.9f, sc * 0.65f),
            };
            AddChild(mesh);
            _sparks.Add(new SparkParticle
            {
                Mesh = mesh,
                Velocity = new Vector3(MathF.Cos(ang) * spd, vy, MathF.Sin(ang) * spd),
                Lifetime = 0.26f + (float)_rng.NextDouble() * 0.38f,
                Gravity = gravity,
                BaseScale = sc,
            });
        }
    }

    private void SpawnFloatingLabel(float x, float z, string label, Color color)
    {
        var isImportant = label.Contains('✦') || label.Contains("获得") || label.Contains("处决") || label.Contains("反击");
        var root = new Node3D { Position = new Vector3(x, isImportant ? 2.55f : 2.15f, z) };
        var textNode = new Label3D
        {
            Text = label,
            Font = _font,
            FontSize = isImportant ? 40 : 32,
            OutlineSize = 9,
            Modulate = color.Lightened(0.28f),
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            PixelSize = 0.0102f,
        };
        root.AddChild(textNode);
        AddChild(root);
        AddAnimated(root, isImportant ? 1.40f : 1.05f, (p, _) =>
        {
            root.Position = new Vector3(x, (isImportant ? 2.55f : 2.15f) + p * 1.25f, z);
            var alpha = p < 0.12f ? p / 0.12f : 1f - Math.Clamp((p - 0.65f) / 0.35f, 0f, 1f);
            var c = color.Lightened(0.28f);
            textNode.Modulate = new Color(c.R, c.G, c.B, alpha);
        });
    }

    private void AddAnimated(Node3D root, float lifetime, Action<float, float> tick)
    {
        var eff = new AnimatedEffect { Root = root, Lifetime = lifetime, Tick = tick };
        _effects.Add(eff);
        tick(0f, 0f);
    }

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        for (int i = _effects.Count - 1; i >= 0; i--)
        {
            var e = _effects[i];
            e.Age += dt;
            if (e.Age >= e.Lifetime)
            {
                e.Root.QueueFree();
                _effects.RemoveAt(i);
                continue;
            }
            e.Tick(Math.Clamp(e.Age / e.Lifetime, 0f, 1f), e.Age);
        }

        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            var s = _sparks[i];
            s.Age += dt;
            if (s.Age >= s.Lifetime)
            {
                s.Mesh.QueueFree();
                _sparks.RemoveAt(i);
                continue;
            }
            s.Velocity.Y -= s.Gravity * dt;
            s.Mesh.Position += s.Velocity * dt;
            if (s.Mesh.Position.Y < 0.08f && s.Velocity.Y < 0f)
            {
                s.Mesh.Position = new Vector3(s.Mesh.Position.X, 0.08f, s.Mesh.Position.Z);
                s.Velocity.Y *= -0.32f;
            }
            var p = s.Age / s.Lifetime;
            var sc = s.BaseScale * (1f - p * 0.85f);
            s.Mesh.Scale = new Vector3(sc * 0.65f, sc * 1.9f, sc * 0.65f);
        }
    }

    // ── Material Factories ──────────────────────────────────────────────────
    private static ShaderMaterial MakeStrokeMat(Shader shader, Color tint, int mode)
    {
        var m = new ShaderMaterial { Shader = shader };
        m.SetShaderParameter("tint", new Vector3(tint.R, tint.G, tint.B));
        if (shader == _strokeShader) m.SetShaderParameter("mode", mode);
        m.SetShaderParameter("alpha", 1f);
        m.SetShaderParameter("head", 0.1f);
        return m;
    }

    private static ShaderMaterial MakeRadialMat(Color tint, int mode)
    {
        var m = new ShaderMaterial { Shader = _radialShader };
        m.SetShaderParameter("tint", new Vector3(tint.R, tint.G, tint.B));
        m.SetShaderParameter("mode", mode);
        m.SetShaderParameter("progress", 0.2f);
        m.SetShaderParameter("alpha", 1f);
        return m;
    }

    private static ShaderMaterial MakeSigilMat(Color tint)
    {
        var m = new ShaderMaterial { Shader = _sigilShader };
        m.SetShaderParameter("tint", new Vector3(tint.R, tint.G, tint.B));
        m.SetShaderParameter("head", 1f);
        m.SetShaderParameter("alpha", 1f);
        return m;
    }

    private static StandardMaterial3D MakeAdditiveBasic(Color color, float alpha) => new()
    {
        AlbedoColor = new Color(color.R, color.G, color.B, alpha),
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        NoDepthTest = false,
        DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
    };

    // ── Procedural High-Craft 3D VFX Mesh Builders ──────────────────────────
    private static ArrayMesh BuildLayeredGrid(int cols, int rows, Func<float, float, Vector3> sample)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var grid = new Vector3[cols + 1, rows + 1];
        for (int c = 0; c <= cols; c++)
            for (int r = 0; r <= rows; r++)
                grid[c, r] = sample(c / (float)cols, r / (float)rows);

        for (int c = 0; c < cols; c++)
        {
            float u0 = c / (float)cols, u1 = (c + 1) / (float)cols;
            for (int r = 0; r < rows; r++)
            {
                float v0 = r / (float)rows, v1 = (r + 1) / (float)rows;
                var a = grid[c, r];
                var b = grid[c + 1, r];
                var d = grid[c, r + 1];
                var e = grid[c + 1, r + 1];

                st.SetUV(new Vector2(u0, v0)); st.AddVertex(a);
                st.SetUV(new Vector2(u1, v0)); st.AddVertex(b);
                st.SetUV(new Vector2(u0, v1)); st.AddVertex(d);

                st.SetUV(new Vector2(u0, v1)); st.AddVertex(d);
                st.SetUV(new Vector2(u1, v0)); st.AddVertex(b);
                st.SetUV(new Vector2(u1, v1)); st.AddVertex(e);
            }
        }
        st.GenerateNormals();
        return st.Commit();
    }

    private static ArrayMesh BuildSlashRibbon(int combo, bool narrow)
    {
        var extent = combo == 3 ? 3.95f : combo == 2 ? 2.65f : 3.20f;
        var sign = combo == 2 ? -1f : 1f;
        return BuildLayeredGrid(40, 5, (u, v) =>
        {
            var a = (u - 0.5f) * extent * sign;
            var waist = MathF.Pow(MathF.Max(0f, MathF.Sin(MathF.PI * u)), 0.64f);
            var outer = (combo == 3 ? 3.05f : 2.58f) * (0.75f + 0.25f * waist) + MathF.Sin(u * 7.8f) * 0.11f;
            var rim = narrow ? outer + 0.22f : outer;
            var loss = narrow ? (0.10f + 0.16f * waist) : (0.18f + (combo == 3 ? 1.55f : 1.22f) * waist);
            var rad = rim - (1f - v) * loss;
            var lift = combo == 2 ? 0.95f - 0.68f * u : combo == 3 ? 0.42f + 0.88f * MathF.Sin(u * MathF.PI) : 0.32f + 0.82f * u;
            return new Vector3(MathF.Sin(a) * rad, lift + MathF.Sin(a) * 0.20f + (v - 0.5f) * 0.22f, MathF.Cos(a) * rad);
        });
    }

    private static ArrayMesh BuildSpiralRibbon(int index)
    {
        return BuildLayeredGrid(48, 4, (u, v) =>
        {
            var phase = index * 2.1f + u * MathF.Tau * (1.38f + index * 0.19f) + (v - 0.5f) * 0.18f;
            var radius = (0.44f + u * 1.18f) * (1f + (v - 0.5f) * 0.26f);
            var curl = MathF.Sin(u * MathF.Tau * 2.3f + index) * 0.10f;
            var lift = 0.14f + u * 3.15f + (v - 0.5f) * (0.56f + u * 0.18f);
            return new Vector3(MathF.Cos(phase) * (radius + curl) + u * 0.20f, lift, MathF.Sin(phase) * (radius + curl));
        });
    }

    private static ArrayMesh BuildIceCrystalMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Color[] faceCols =
        [
            Color.FromHtml("#0d4672"), Color.FromHtml("#71bad5"), Color.FromHtml("#2e79ab"),
            Color.FromHtml("#b6eaf5"), Color.FromHtml("#346797"), Color.FromHtml("#96e5f2"),
        ];
        Vector3 Vtx(int j, int level)
        {
            var a = j / 6f * MathF.Tau;
            var r = level == 0 ? 0.50f : 0.42f + 0.09f * MathF.Sin(j * 2.4f);
            return new Vector3(MathF.Cos(a) * r + (level > 0 ? 0.12f : 0f), level == 0 ? 0f : 0.62f + 0.10f * MathF.Sin(j * 2.7f), MathF.Sin(a) * r + (level > 0 ? 0.08f : 0f));
        }
        var tip = new Vector3(0.24f, 1.05f, 0.16f);
        for (int i = 0; i < 6; i++)
        {
            var c = faceCols[i];
            var cTip = c.Lightened(0.32f);
            var b0 = Vtx(i, 0); var b1 = Vtx(i + 1, 0);
            var m0 = Vtx(i, 1); var m1 = Vtx(i + 1, 1);
            st.SetColor(c); st.AddVertex(b0); st.SetColor(c); st.AddVertex(m0); st.SetColor(c); st.AddVertex(m1);
            st.SetColor(c); st.AddVertex(b0); st.SetColor(c); st.AddVertex(m1); st.SetColor(c); st.AddVertex(b1);
            st.SetColor(c); st.AddVertex(m0); st.SetColor(cTip); st.AddVertex(tip); st.SetColor(c); st.AddVertex(m1);
        }
        st.GenerateNormals();
        return st.Commit();
    }

    private static ArrayMesh BuildSpiritSwordMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        void Face(Vector3 a, Vector3 b, Vector3 c, Color col)
        {
            st.SetColor(col); st.AddVertex(a);
            st.SetColor(col); st.AddVertex(b);
            st.SetColor(col); st.AddVertex(c);
        }
        Vector3[] blade = [new(-0.17f, -0.19f, 0), new(0, -0.19f, 0.052f), new(0.17f, -0.19f, 0), new(0, -0.19f, -0.052f)];
        var tip = new Vector3(0, 1.48f, 0);
        Color[] edgeCols = [Color.FromHtml("#e8fcff"), Color.FromHtml("#7ce9f7"), Color.FromHtml("#befaff"), Color.FromHtml("#5c96dd")];
        for (int i = 0; i < 4; i++)
            Face(blade[i], blade[(i + 1) % 4], tip, edgeCols[i]);

        var gold = Color.FromHtml("#ffdc9f");
        Face(new(-0.44f, -0.21f, 0), new(-0.32f, -0.08f, 0), new(0, -0.24f, 0.09f), gold);
        Face(new(0.44f, -0.21f, 0), new(0, -0.24f, 0.09f), new(0.32f, -0.08f, 0), gold);
        Face(new(-0.09f, -0.20f, 0), new(0, -0.76f, 0.03f), new(0.09f, -0.20f, 0), Color.FromHtml("#6da5cb"));
        Face(new(-0.13f, -0.64f, 0), new(0, -0.77f, 0), new(0.13f, -0.64f, 0), Color.FromHtml("#f2ca89"));
        st.GenerateNormals();
        return st.Commit();
    }

    private static ArrayMesh BuildBellMesh()
    {
        // Lathed ancient Xianxia bronze bell profile
        (float R, float Y)[] prof =
        [
            (0.58f, 0.00f), (0.60f, 0.07f), (0.49f, 0.16f), (0.38f, 0.34f),
            (0.32f, 0.56f), (0.28f, 0.68f), (0.20f, 0.78f), (0.06f, 0.84f),
        ];
        const int segs = 24;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int r = 0; r < prof.Length - 1; r++)
        {
            for (int s = 0; s < segs; s++)
            {
                float a0 = s * MathF.Tau / segs, a1 = (s + 1) * MathF.Tau / segs;
                var p00 = new Vector3(MathF.Cos(a0) * prof[r].R, prof[r].Y, MathF.Sin(a0) * prof[r].R);
                var p10 = new Vector3(MathF.Cos(a1) * prof[r].R, prof[r].Y, MathF.Sin(a1) * prof[r].R);
                var p01 = new Vector3(MathF.Cos(a0) * prof[r + 1].R, prof[r + 1].Y, MathF.Sin(a0) * prof[r + 1].R);
                var p11 = new Vector3(MathF.Cos(a1) * prof[r + 1].R, prof[r + 1].Y, MathF.Sin(a1) * prof[r + 1].R);
                st.AddVertex(p00); st.AddVertex(p10); st.AddVertex(p01);
                st.AddVertex(p01); st.AddVertex(p10); st.AddVertex(p11);
            }
        }
        st.GenerateNormals();
        return st.Commit();
    }

    private static ArrayMesh BuildSparkDiamondMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        Vector3 top = new(0, 1, 0), bot = new(0, -1, 0);
        Vector3[] mid = [new(1, 0, 0), new(0, 0, 1), new(-1, 0, 0), new(0, 0, -1)];
        for (int i = 0; i < 4; i++)
        {
            var a = mid[i]; var b = mid[(i + 1) % 4];
            st.AddVertex(top); st.AddVertex(a); st.AddVertex(b);
            st.AddVertex(bot); st.AddVertex(b); st.AddVertex(a);
        }
        st.GenerateNormals();
        return st.Commit();
    }

    private static ArrayMesh BuildLightningMesh(Vector3 start, Vector3 end, float width, Random rng)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        void AddSegmentRibbon(Vector3 a, Vector3 b, float w)
        {
            var d = (b - a).Normalized();
            var sideA = d.Cross(Vector3.Right).LengthSquared() > 0.05f ? d.Cross(Vector3.Right).Normalized() : d.Cross(Vector3.Forward).Normalized();
            var sideB = d.Cross(sideA).Normalized();
            foreach (var side in new[] { sideA, sideB })
            {
                var p0 = a - side * w; var p1 = a + side * w;
                var p2 = b - side * (w * 0.85f); var p3 = b + side * (w * 0.85f);
                st.AddVertex(p0); st.AddVertex(p1); st.AddVertex(p2);
                st.AddVertex(p2); st.AddVertex(p1); st.AddVertex(p3);
            }
        }

        const int segs = 10;
        var prev = start;
        for (int i = 1; i <= segs; i++)
        {
            var t = i / (float)segs;
            var jitter = (1f - MathF.Abs(t - 0.5f) * 1.8f) * 0.62f;
            var cur = start.Lerp(end, t);
            if (i < segs)
            {
                cur += new Vector3(((float)rng.NextDouble() - 0.5f) * jitter, 0f, ((float)rng.NextDouble() - 0.5f) * jitter);
            }
            AddSegmentRibbon(prev, cur, width * (1.15f - t * 0.45f));
            // Add jagged fork branch mid-way!
            if (i is 3 or 6)
            {
                var forkEnd = cur + new Vector3(((float)rng.NextDouble() - 0.5f) * 1.4f, -0.9f, ((float)rng.NextDouble() - 0.5f) * 1.4f);
                AddSegmentRibbon(cur, forkEnd, width * 0.52f);
            }
            prev = cur;
        }
        return st.Commit();
    }

    private static ArrayMesh BuildSpiderWebMesh()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int spokes = 9;
        void AddStrip(Vector3 a, Vector3 b, float w)
        {
            var d = (b - a).Normalized();
            var side = new Vector3(-d.Z, 0f, d.X) * w;
            st.AddVertex(a - side); st.AddVertex(a + side); st.AddVertex(b - side);
            st.AddVertex(b - side); st.AddVertex(a + side); st.AddVertex(b + side);
        }
        for (int i = 0; i < spokes; i++)
        {
            float a0 = i * MathF.Tau / spokes, a1 = (i + 1) * MathF.Tau / spokes;
            AddStrip(Vector3.Zero, new Vector3(MathF.Sin(a0), 0f, MathF.Cos(a0)), 0.018f);
            for (int ring = 1; ring <= 4; ring++)
            {
                var r = ring * 0.22f;
                AddStrip(new Vector3(MathF.Sin(a0) * r, 0f, MathF.Cos(a0) * r), new Vector3(MathF.Sin(a1) * r, 0f, MathF.Cos(a1) * r), 0.015f);
            }
        }
        st.GenerateNormals();
        return st.Commit();
    }
}
