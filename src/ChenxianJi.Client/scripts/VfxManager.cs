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
    }

    private readonly List<ActiveEffect> _active = [];
    private SystemFont _font = WorldBuilder.CreateCjkFont();

    public void SetFont(SystemFont font) => _font = font;

    public void Spawn(CombatEffectEvent ev)
    {
        var color = ev.Element switch
        {
            ElementType.Frost => new Color(0.48f, 0.88f, 1.0f),
            ElementType.Fire => new Color(1.0f, 0.48f, 0.24f),
            ElementType.Thunder => new Color(0.76f, 0.62f, 1.0f),
            _ => new Color(0.96f, 0.90f, 0.72f),
        };

        var root = new Node3D { Position = new Vector3(ev.X, 0.35f, ev.Z) };
        AddChild(root);

        if (ev.Kind == ActionKind.SwordSlash)
        {
            var yaw = MathF.Atan2(ev.DirX, ev.DirZ);
            root.Rotation = new Vector3(0, yaw, 0);
            root.AddChild(new MeshInstance3D
            {
                Mesh = new BoxMesh { Size = new Vector3(2.2f, 0.08f, 0.35f) },
                MaterialOverride = WorldBuilder.MakeMat(color, 0.1f, emission: color, emissionEnergy: 2.2f),
            });
            _active.Add(new ActiveEffect { Node = root, Lifetime = 0.22f, ExpandRate = 2.4f });
        }
        else if (ev.Kind == ActionKind.CastSpell)
        {
            var mesh = new MeshInstance3D
            {
                Mesh = ev.Element == ElementType.Fire
                    ? new CylinderMesh { TopRadius = 1.2f, BottomRadius = 0.6f, Height = 2.6f, RadialSegments = 12 }
                    : new TorusMesh { InnerRadius = 0.8f, OuterRadius = 1.25f, Rings = 24, RingSegments = 8 },
                MaterialOverride = WorldBuilder.MakeMat(color, 0.15f, emission: color, emissionEnergy: 2.5f),
            };
            root.AddChild(mesh);
            _active.Add(new ActiveEffect { Node = root, Lifetime = 0.48f, ExpandRate = 3.2f, RiseSpeed = ev.Element == ElementType.Fire ? 1.4f : 0.2f });
        }
        else
        {
            root.AddChild(new MeshInstance3D
            {
                Mesh = new TorusMesh { InnerRadius = 0.45f, OuterRadius = 0.65f, Rings = 18, RingSegments = 6 },
                MaterialOverride = WorldBuilder.MakeMat(color, 0.2f, emission: color, emissionEnergy: 2.0f),
            });
            _active.Add(new ActiveEffect { Node = root, Lifetime = 0.38f, ExpandRate = 2.2f, RiseSpeed = 0.4f });
        }

        if (!string.IsNullOrWhiteSpace(ev.Label))
        {
            var textNode = new Label3D
            {
                Position = new Vector3(ev.X, 2.1f, ev.Z),
                Text = ev.Label,
                Font = _font,
                FontSize = 36,
                OutlineSize = 9,
                Modulate = color.Lightened(0.25f),
                Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
                PixelSize = 0.011f,
            };
            AddChild(textNode);
            _active.Add(new ActiveEffect { Node = textNode, Lifetime = 1.15f, RiseSpeed = 1.35f });
        }
    }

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
            item.Node.Position += new Vector3(0, item.RiseSpeed * dt, 0);
            if (item.ExpandRate > 0f)
            {
                item.Node.Scale += Vector3.One * (item.ExpandRate * dt);
            }
        }
    }
}
