using ChenxianJi.Core;
using Godot;

namespace ChenxianJi.Client;

public sealed partial class VfxManager : Node3D
{
    private sealed class ActiveEffect
    {
        public required Node3D Node;
        public float Age;
        public float Lifetime;
        public float RiseSpeed;
        public float ExpandRate;
        public float SpinSpeed;
        public Vector3 Velocity;
    }

    private readonly List<ActiveEffect> _active = [];
    private SystemFont _font = WorldBuilder.CreateCjkFont();

    public void SetFont(SystemFont font) => _font = font;

    public void Spawn(CombatEffectEvent ev)
    {
        var color = !string.IsNullOrEmpty(ev.ColorHex)
            ? Color.FromHtml(ev.ColorHex)
            : ev.Element switch
            {
                ElementType.Frost => new Color(0.48f, 0.88f, 1.0f),
                ElementType.Fire => new Color(1.0f, 0.48f, 0.24f),
                ElementType.Thunder => new Color(0.76f, 0.62f, 1.0f),
                _ => new Color(0.96f, 0.90f, 0.72f),
            };

        var root = new Node3D { Position = new Vector3(ev.X, 0.35f, ev.Z) };
        AddChild(root);
        var yaw = MathF.Atan2(ev.DirX, ev.DirZ);

        if (ev.Tag.StartsWith("beast:"))
        {
            SpawnBeastSkillVfx(root, ev.Tag[6..], yaw, MathF.Max(1.4f, ev.Radius), color);
        }
        else if (ev.Tag.StartsWith("reaction:"))
        {
            SpawnReactionVfx(root, ev.Tag[9..], MathF.Max(2.5f, ev.Radius), color);
        }
        else if (ev.Tag is "bell" or "parry" or "execution" or "poise_break")
        {
            SpawnBellVfx(root, ev.Tag, MathF.Max(2.6f, ev.Radius), color);
        }
        else if (ev.Tag is "swords" or "sword_rain")
        {
            SpawnMyriadSwordsVfx(root, ev.Tag == "sword_rain", color);
        }
        else if (ev.Tag == "shadow")
        {
            SpawnThunderPillarVfx(root, color, 2.4f);
        }
        else if (ev.Kind == ActionKind.SwordSlash)
        {
            var isCounter = ev.Tag == "slash:counter";
            var isThird = ev.Tag == "slash:3" || isCounter;
            root.Rotation = new Vector3(0, yaw, 0);
            var width = isCounter ? 3.2f : isThird ? 2.8f : 2.1f;
            var slashMat = WorldBuilder.MakeMat(color, 0.1f, emission: color, emissionEnergy: isThird ? 3.2f : 2.2f);
            root.AddChild(new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = width * 0.42f, OuterRadius = width * 0.54f, Rings = 20, RingSegments = 6 },
                Scale = new Vector3(1.1f, 0.22f, 0.75f),
                MaterialOverride = slashMat,
            });
            _active.Add(new ActiveEffect { Node = root, Lifetime = isThird ? 0.30f : 0.22f, ExpandRate = 2.8f, SpinSpeed = isCounter ? 8.5f : 5.0f });
        }
        else if (ev.Kind == ActionKind.CastSpell && ev.Tag != "hit")
        {
            if (ev.Element == ElementType.Fire)
            {
                // 离火龙卷: swirling rising fiery vortex!
                root.AddChild(new MeshInstance3D
                {
                    Position = new Vector3(0, 1.1f, 0),
                    Mesh = new CylinderMesh { TopRadius = 1.6f, BottomRadius = 0.55f, Height = 2.8f, RadialSegments = 14 },
                    MaterialOverride = MakeTransparentGlow(color, 0.65f, 2.8f),
                });
                root.AddChild(new MeshInstance3D
                {
                    Position = new Vector3(0, 0.1f, 0),
                    Mesh = new TorusMesh { InnerRadius = 1.0f, OuterRadius = 1.5f, Rings = 22, RingSegments = 6 },
                    MaterialOverride = WorldBuilder.MakeMat(color, 0.1f, emission: color, emissionEnergy: 2.6f),
                });
                _active.Add(new ActiveEffect { Node = root, Lifetime = 0.55f, ExpandRate = 2.6f, RiseSpeed = 1.1f, SpinSpeed = 7.5f });
            }
            else if (ev.Element == ElementType.Thunder)
            {
                // 惊雷剑气: sky-to-ground lightning pillar + shock ring
                SpawnThunderPillarVfx(root, color, 2.2f);
            }
            else
            {
                // 寒魄新星: frost nova expanding ring + crystal shards
                root.AddChild(new MeshInstance3D
                {
                    Mesh = new TorusMesh { InnerRadius = 0.9f, OuterRadius = 1.45f, Rings = 24, RingSegments = 6 },
                    MaterialOverride = WorldBuilder.MakeMat(color, 0.12f, emission: color, emissionEnergy: 2.6f),
                });
                for (int i = 0; i < 6; i++)
                {
                    var ang = i * MathF.Tau / 6f;
                    root.AddChild(new MeshInstance3D
                    {
                        Position = new Vector3(MathF.Cos(ang) * 1.1f, 0.45f, MathF.Sin(ang) * 1.1f),
                        Rotation = new Vector3(0.35f, -ang, 0f),
                        Mesh = new CylinderMesh { TopRadius = 0.02f, BottomRadius = 0.16f, Height = 1.05f, RadialSegments = 5 },
                        MaterialOverride = WorldBuilder.MakeMat(color.Lightened(0.25f), 0.12f, emission: color, emissionEnergy: 2.4f),
                    });
                }
                _active.Add(new ActiveEffect { Node = root, Lifetime = 0.52f, ExpandRate = 3.6f, RiseSpeed = 0.2f });
            }
        }
        else if (ev.Tag == "hit")
        {
            root.AddChild(new MeshInstance3D
            {
                Position = new Vector3(0, 0.7f, 0),
                Mesh = new SphereMesh { Radius = 0.34f, Height = 0.68f, RadialSegments = 8, Rings = 6 },
                MaterialOverride = MakeTransparentGlow(color, 0.72f, 2.8f),
            });
            _active.Add(new ActiveEffect { Node = root, Lifetime = 0.24f, ExpandRate = 3.8f });
        }
        else
        {
            root.AddChild(new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.45f, OuterRadius = 0.68f, Rings = 18, RingSegments = 6 },
                MaterialOverride = WorldBuilder.MakeMat(color, 0.2f, emission: color, emissionEnergy: 2.0f),
            });
            _active.Add(new ActiveEffect { Node = root, Lifetime = 0.38f, ExpandRate = 2.2f, RiseSpeed = 0.35f });
        }

        if (!string.IsNullOrWhiteSpace(ev.Label))
        {
            var isImportant = ev.Label.Contains('✦') || ev.Label.Contains("获得") || ev.Label.Contains("处决") || ev.Label.Contains("反击");
            var textNode = new Label3D
            {
                Position = new Vector3(ev.X, isImportant ? 2.55f : 2.15f, ev.Z),
                Text = ev.Label,
                Font = _font,
                FontSize = isImportant ? 42 : 34,
                OutlineSize = 9,
                Modulate = color.Lightened(0.28f),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                PixelSize = 0.0105f,
            };
            AddChild(textNode);
            _active.Add(new ActiveEffect { Node = textNode, Lifetime = isImportant ? 1.45f : 1.10f, RiseSpeed = 1.25f });
        }
    }

    private void SpawnBeastSkillVfx(Node3D root, string species, float yaw, float reach, Color color)
    {
        root.Rotation = new Vector3(0, yaw, 0);
        if (species is "dragon" or "lion")
        {
            // Directional beam/breath blast!
            for (int i = 0; i < 3; i++)
            {
                root.AddChild(new MeshInstance3D
                {
                    Position = new Vector3(0, 0.55f, 0.6f + i * 0.85f),
                    Rotation = new Vector3(MathF.PI * 0.5f, 0, 0),
                    Mesh = new TorusMesh { InnerRadius = 0.35f + i * 0.15f, OuterRadius = 0.52f + i * 0.18f, Rings = 18, RingSegments = 6 },
                    MaterialOverride = WorldBuilder.MakeMat(color, 0.1f, emission: color, emissionEnergy: 3.0f),
                });
            }
            _active.Add(new ActiveEffect { Node = root, Lifetime = 0.55f, ExpandRate = 1.8f });
        }
        else if (species is "elephant" or "bear" or "ox")
        {
            // Heavy earth quake double shockwave
            root.AddChild(new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = reach * 0.42f, OuterRadius = reach * 0.58f, Rings = 24, RingSegments = 6 },
                MaterialOverride = WorldBuilder.MakeMat(color, 0.15f, emission: color, emissionEnergy: 2.4f),
            });
            _active.Add(new ActiveEffect { Node = root, Lifetime = 0.52f, ExpandRate = 3.2f });
        }
        else if (species == "spider")
        {
            // Poison mist web disc
            root.AddChild(new MeshInstance3D
            {
                Position = new Vector3(0, -0.22f, 0.4f),
                Mesh = new CylinderMesh { TopRadius = reach * 0.9f, BottomRadius = reach * 0.9f, Height = 0.06f, RadialSegments = 16 },
                MaterialOverride = MakeTransparentGlow(color, 0.55f, 2.2f),
            });
            _active.Add(new ActiveEffect { Node = root, Lifetime = 0.78f, ExpandRate = 0.5f });
        }
        else
        {
            // Sweeping claw / fang / wind / water wave slash
            root.AddChild(new MeshInstance3D
            {
                Position = new Vector3(0, 0.35f, 0.3f),
                Mesh = new TorusMesh { InnerRadius = reach * 0.32f, OuterRadius = reach * 0.48f, Rings = 20, RingSegments = 6 },
                Scale = new Vector3(1.1f, 0.25f, 1.0f),
                MaterialOverride = WorldBuilder.MakeMat(color, 0.12f, emission: color, emissionEnergy: 2.6f),
            });
            _active.Add(new ActiveEffect { Node = root, Lifetime = 0.42f, ExpandRate = 2.8f, SpinSpeed = 4.2f });
        }
    }

    private void SpawnReactionVfx(Node3D root, string kind, float radius, Color color)
    {
        var rColor = kind switch
        {
            "steam" => new Color(1.0f, 0.72f, 0.50f),
            "shatter" => new Color(0.62f, 0.86f, 1.0f),
            _ => new Color(1.0f, 0.62f, 0.52f),
        };
        root.AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = radius * 0.30f, OuterRadius = radius * 0.42f, Rings = 28, RingSegments = 6 },
            MaterialOverride = WorldBuilder.MakeMat(rColor, 0.1f, emission: rColor, emissionEnergy: 3.4f),
        });
        root.AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, 1.6f, 0),
            Mesh = new CylinderMesh { TopRadius = 0.45f, BottomRadius = 0.95f, Height = 3.8f, RadialSegments = 12 },
            MaterialOverride = MakeTransparentGlow(rColor, 0.62f, 3.2f),
        });
        _active.Add(new ActiveEffect { Node = root, Lifetime = 0.65f, ExpandRate = 3.8f, SpinSpeed = 4.0f });
    }

    private void SpawnBellVfx(Node3D root, string kind, float radius, Color color)
    {
        var gold = new Color(1.0f, 0.88f, 0.54f);
        root.AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = 0.65f, OuterRadius = 0.98f, Rings = 28, RingSegments = 8 },
            MaterialOverride = WorldBuilder.MakeMat(gold, 0.1f, emission: gold, emissionEnergy: 3.4f),
        });
        if (kind is "execution" or "parry")
        {
            root.AddChild(new MeshInstance3D
            {
                Position = new Vector3(0, 2.2f, 0),
                Mesh = new CylinderMesh { TopRadius = 0.35f, BottomRadius = 1.25f, Height = 5.2f, RadialSegments = 14 },
                MaterialOverride = MakeTransparentGlow(gold, 0.70f, 3.8f),
            });
        }
        _active.Add(new ActiveEffect { Node = root, Lifetime = kind == "execution" ? 0.72f : 0.52f, ExpandRate = MathF.Max(3.6f, radius * 1.15f) });
    }

    private void SpawnMyriadSwordsVfx(Node3D root, bool isRainBlade, Color color)
    {
        var gold = new Color(1.0f, 0.82f, 0.34f);
        if (isRainBlade)
        {
            // Spawn 3 sleek golden flying swords raining straight down onto the target!
            for (int i = 0; i < 3; i++)
            {
                var angle = i * MathF.Tau / 3f;
                var bladeNode = new Node3D
                {
                    Position = root.Position + new Vector3(MathF.Cos(angle) * 0.65f, 4.8f + i * 0.65f, MathF.Sin(angle) * 0.65f),
                };
                bladeNode.AddChild(new MeshInstance3D
                {
                    Mesh = new BoxMesh { Size = new Vector3(0.10f, 1.75f, 0.06f) },
                    MaterialOverride = WorldBuilder.MakeMat(gold, 0.18f, metallic: 0.4f, emission: gold, emissionEnergy: 1.9f),
                });
                bladeNode.AddChild(new MeshInstance3D
                {
                    Position = new Vector3(0, 0.68f, 0),
                    Mesh = new BoxMesh { Size = new Vector3(0.42f, 0.07f, 0.10f) },
                    MaterialOverride = WorldBuilder.MakeMat(color, 0.18f, emission: color, emissionEnergy: 1.4f),
                });
                AddChild(bladeNode);
                _active.Add(new ActiveEffect
                {
                    Node = bladeNode,
                    Lifetime = 0.42f,
                    Velocity = new Vector3(0f, -11.5f, 0f),
                });
            }
        }
        // Refined translucent golden Xianxia rune ring
        root.AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, -0.22f, 0),
            Mesh = new PlaneMesh { Size = new Vector2(2.6f, 2.6f) },
            MaterialOverride = ArtKit.CreateRuneRingMat(new Color(1.0f, 0.84f, 0.40f, 0.92f), speed: 2.2f),
        });
        _active.Add(new ActiveEffect { Node = root, Lifetime = 0.55f, ExpandRate = 1.6f });
    }

    private void SpawnThunderPillarVfx(Node3D root, Color color, float radius)
    {
        root.AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, 3.0f, 0),
            Mesh = new CylinderMesh { TopRadius = 0.22f, BottomRadius = 0.42f, Height = 6.2f, RadialSegments = 8 },
            MaterialOverride = WorldBuilder.MakeMat(color.Lightened(0.3f), 0.1f, emission: color, emissionEnergy: 3.8f),
        });
        root.AddChild(new MeshInstance3D
        {
            Mesh = new TorusMesh { InnerRadius = radius * 0.35f, OuterRadius = radius * 0.52f, Rings = 22, RingSegments = 6 },
            MaterialOverride = WorldBuilder.MakeMat(color, 0.12f, emission: color, emissionEnergy: 3.0f),
        });
        _active.Add(new ActiveEffect { Node = root, Lifetime = 0.44f, ExpandRate = 3.4f });
    }

    private static StandardMaterial3D MakeTransparentGlow(Color color, float alpha, float emissionEnergy) => new()
    {
        AlbedoColor = new Color(color.R, color.G, color.B, alpha),
        EmissionEnabled = true,
        Emission = color,
        EmissionEnergyMultiplier = emissionEnergy,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        Roughness = 0.2f,
    };

    public override void _Process(double delta)
    {
        var dt = (float)delta;
        for (int i = _active.Count - 1; i >= 0; i--)
        {
            var item = _active[i];
            item.Age += dt;
            if (item.Age >= item.Lifetime)
            {
                item.Node.QueueFree();
                _active.RemoveAt(i);
                continue;
            }
            item.Node.Position += new Vector3(0, item.RiseSpeed * dt, 0) + item.Velocity * dt;
            if (item.ExpandRate > 0f)
            {
                item.Node.Scale += Vector3.One * (item.ExpandRate * dt);
            }
            if (item.SpinSpeed != 0f)
            {
                item.Node.RotateY(item.SpinSpeed * dt);
            }
        }
    }
}
