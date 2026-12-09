using Godot;

namespace ChenxianJi.Client;

public static class MeshKit
{
    public static ArrayMesh CreateCurvedChineseRoof(
        float width,
        float depth,
        float eavesY,
        Color[] tilePalette,
        bool goldEaveTrim = true,
        bool snowy = false)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        float[] pitches = [0f, 0.19f, 0.40f, 0.62f, 0.82f, 1.0f];
        int columns = Math.Max(6, (int)MathF.Ceiling(width / 0.36f));

        Vector3 RoofPoint(float u, float t, float side, float rise = 0f)
        {
            var x = u * width * (0.55f - 0.085f * t);
            var y = eavesY + 1.62f * MathF.Pow(t, 1.48f) + 0.25f * MathF.Pow(MathF.Abs(u), 6f) * (1f - t) + rise;
            var z = side * depth * 0.61f * (1f - t);
            return new Vector3(x, y, z);
        }

        void AddQuad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Color col)
        {
            var n = (p1 - p0).Cross(p2 - p0).Normalized();
            st.SetColor(col);
            st.SetNormal(n);
            st.AddVertex(p0);
            st.AddVertex(p1);
            st.AddVertex(p2);

            st.AddVertex(p0);
            st.AddVertex(p2);
            st.AddVertex(p3);
        }

        var gold = new Color(0.84f, 0.71f, 0.42f);
        var gableCol = tilePalette[0].Lightened(0.08f);
        var snowCol = new Color(0.89f, 0.92f, 0.95f);

        foreach (var side in new[] { -1f, 1f })
        {
            for (int row = 0; row < pitches.Length - 1; row++)
            {
                var a = pitches[row];
                var b = pitches[row + 1];
                for (int col = 0; col < columns; col++)
                {
                    var u = -1f + 2f * col / columns;
                    var v = -1f + 2f * (col + 1) / columns;
                    var c = tilePalette[(col + (col % 3) * 2 + row * 3) % tilePalette.Length];

                    var p0 = RoofPoint(u, a, side);
                    var p1 = RoofPoint(v, a, side);
                    var p2 = RoofPoint(v, b, side);
                    var p3 = RoofPoint(u, b, side);

                    if (side > 0)
                        AddQuad(p0, p1, p2, p3, c);
                    else
                        AddQuad(p1, p0, p3, p2, c);

                    // Subtle organic snow drift patches resting on snowy northern roofs
                    if (snowy && row is 1 or 2 && ((col + (int)(side + 2)) % 7 is 1 or 2 or 3))
                    {
                        var sp0 = RoofPoint(u, a, side, 0.045f);
                        var sp1 = RoofPoint(v, a, side, 0.045f);
                        var sp2 = RoofPoint(v, b, side, 0.045f);
                        var sp3 = RoofPoint(u, b, side, 0.045f);
                        if (side > 0)
                            AddQuad(sp0, sp1, sp2, sp3, snowCol);
                        else
                            AddQuad(sp1, sp0, sp3, sp2, snowCol);
                    }

                    if (goldEaveTrim && row == 0 && col % 2 == 0)
                    {
                        var g0 = RoofPoint(u, a, side, 0.025f);
                        var g1 = RoofPoint(v, a, side, 0.025f);
                        var g2 = RoofPoint(v, a + 0.045f, side, 0.025f);
                        var g3 = RoofPoint(u, a + 0.045f, side, 0.025f);
                        if (side > 0)
                            AddQuad(g0, g1, g2, g3, gold);
                        else
                            AddQuad(g1, g0, g3, g2, gold);
                    }
                }

                if (side > 0)
                {
                    AddQuad(RoofPoint(-1, a, -1), RoofPoint(-1, a, 1), RoofPoint(-1, b, 1), RoofPoint(-1, b, -1), gableCol);
                    AddQuad(RoofPoint(1, a, 1), RoofPoint(1, a, -1), RoofPoint(1, b, -1), RoofPoint(1, b, 1), gableCol);
                }
            }
        }

        return st.Commit();
    }

    public static ArrayMesh CreateFacetedRockMesh(int seed = 1)
    {
        // True flat-shaded icosahedron with subtle organic rock displacement
        float t = (1f + MathF.Sqrt(5f)) * 0.5f;
        Vector3[] baseVerts =
        [
            new(-1, t, 0), new(1, t, 0), new(-1, -t, 0), new(1, -t, 0),
            new(0, -1, t), new(0, 1, t), new(0, -1, -t), new(0, 1, -t),
            new(t, 0, -1), new(t, 0, 1), new(-t, 0, -1), new(-t, 0, 1),
        ];
        var rng = new Random(seed);
        for (int i = 0; i < baseVerts.Length; i++)
        {
            var jitter = 0.88f + (float)rng.NextDouble() * 0.24f;
            baseVerts[i] = baseVerts[i].Normalized() * jitter;
        }

        int[] faces =
        [
            0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11,
            1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9,
            4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1,
        ];

        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < faces.Length; i += 3)
        {
            var a = baseVerts[faces[i]];
            var b = baseVerts[faces[i + 1]];
            var c = baseVerts[faces[i + 2]];
            var n = (b - a).Cross(c - a).Normalized();
            st.SetNormal(n);
            st.AddVertex(a);
            st.AddVertex(b);
            st.AddVertex(c);
        }
        return st.Commit();
    }

    public static ArrayMesh CreateSnowDriftMesh(float width, float depth, float seed)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const int segs = 12;
        var rim = new Vector3[segs];
        for (int i = 0; i < segs; i++)
        {
            var angle = i * MathF.PI * 2f / segs;
            var r = 0.78f + 0.18f * MathF.Sin(i * 2.4f + seed);
            rim[i] = new Vector3(width * MathF.Cos(angle) * r, 0.01f, depth * MathF.Sin(angle) * r);
        }
        var center = new Vector3(0, 0.075f, 0);
        for (int i = 0; i < segs; i++)
        {
            var a = rim[(i + 1) % segs];
            var b = rim[i];
            var n = (a - center).Cross(b - center).Normalized();
            st.SetNormal(n);
            st.AddVertex(center);
            st.AddVertex(a);
            st.AddVertex(b);
        }
        return st.Commit();
    }

    public static ArrayMesh CreateLoftedSectionMesh((float Y, float X, float Z, float W, float D)[] rows, int sides = 12, float folds = 0f)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);

        var grid = new Vector3[rows.Length, sides];
        for (int r = 0; r < rows.Length; r++)
        {
            var (y, ox, oz, w, d) = rows[r];
            for (int s = 0; s < sides; s++)
            {
                var ang = s * MathF.PI * 2f / sides;
                var fold = 1f + folds * MathF.Cos(ang * 5f + r * 0.69f);
                grid[r, s] = new Vector3(ox + MathF.Cos(ang) * w * fold, y, oz + MathF.Sin(ang) * d * fold);
            }
        }

        for (int r = 0; r < rows.Length - 1; r++)
        {
            for (int s = 0; s < sides; s++)
            {
                var ns = (s + 1) % sides;
                var p0 = grid[r, s];
                var p1 = grid[r, ns];
                var p2 = grid[r + 1, ns];
                var p3 = grid[r + 1, s];

                var n1 = (p3 - p0).Cross(p1 - p0).Normalized();
                st.SetNormal(n1);
                st.AddVertex(p0);
                st.AddVertex(p3);
                st.AddVertex(p1);

                var n2 = (p3 - p1).Cross(p2 - p1).Normalized();
                st.SetNormal(n2);
                st.AddVertex(p1);
                st.AddVertex(p3);
                st.AddVertex(p2);
            }
        }

        // Top & bottom caps
        for (int s = 1; s < sides - 1; s++)
        {
            st.SetNormal(Vector3.Down);
            st.AddVertex(grid[0, 0]);
            st.AddVertex(grid[0, s]);
            st.AddVertex(grid[0, s + 1]);

            var last = rows.Length - 1;
            st.SetNormal(Vector3.Up);
            st.AddVertex(grid[last, 0]);
            st.AddVertex(grid[last, s + 1]);
            st.AddVertex(grid[last, s]);
        }

        return st.Commit();
    }

    public static ImageTexture CreateHexagramArrayTexture(Color lineColor)
    {
        const int size = 256;
        var img = Image.CreateEmpty(size, size, false, Image.Format.Rgba8);
        var cx = size * 0.5f;
        var cy = size * 0.5f;

        void Plot(int x, int y, Color c)
        {
            if (x >= 0 && x < size && y >= 0 && y < size)
                img.SetPixel(x, y, c);
        }

        void DrawCircle(float radius, float thickness)
        {
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    var d = MathF.Abs(MathF.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - radius);
                    if (d <= thickness)
                    {
                        var a = Math.Clamp(1f - d / thickness, 0f, 1f) * lineColor.A;
                        var prev = img.GetPixel(x, y);
                        Plot(x, y, new Color(lineColor.R, lineColor.G, lineColor.B, MathF.Max(prev.A, a)));
                    }
                }
            }
        }

        void DrawLine(Vector2 a, Vector2 b, float thickness)
        {
            var steps = (int)(a.DistanceTo(b) * 1.5f) + 1;
            for (int i = 0; i <= steps; i++)
            {
                var p = a.Lerp(b, i / (float)steps);
                var ix = (int)MathF.Round(p.X);
                var iy = (int)MathF.Round(p.Y);
                for (int dy = -2; dy <= 2; dy++)
                {
                    for (int dx = -2; dx <= 2; dx++)
                    {
                        var dist = MathF.Sqrt(dx * dx + dy * dy);
                        if (dist <= thickness)
                        {
                            var alpha = (1f - dist / thickness) * lineColor.A;
                            var px = ix + dx;
                            var py = iy + dy;
                            if (px >= 0 && px < size && py >= 0 && py < size)
                            {
                                var prev = img.GetPixel(px, py);
                                Plot(px, py, new Color(lineColor.R, lineColor.G, lineColor.B, MathF.Max(prev.A, alpha)));
                            }
                        }
                    }
                }
            }
        }

        DrawCircle(44f, 2.2f);
        DrawCircle(82f, 2.2f);
        DrawCircle(108f, 2.4f);
        DrawCircle(116f, 2.0f);

        // 8 Bagua radial ticks
        for (int i = 0; i < 8; i++)
        {
            var ang = i * MathF.PI * 2f / 8f;
            var p0 = new Vector2(cx + MathF.Cos(ang) * 85f, cy + MathF.Sin(ang) * 85f);
            var p1 = new Vector2(cx + MathF.Cos(ang) * 104f, cy + MathF.Sin(ang) * 104f);
            DrawLine(p0, p1, 2.2f);
        }

        // Hexagram (two interlocking triangles, matching xuejin-wendao teleport array)
        foreach (var shift in new[] { 0f, MathF.PI / 3f })
        {
            var pts = new Vector2[3];
            for (int i = 0; i < 3; i++)
            {
                var ang = (i / 3f - 0.25f) * MathF.PI * 2f + shift;
                pts[i] = new Vector2(cx + MathF.Cos(ang) * 80f, cy + MathF.Sin(ang) * 80f);
            }
            DrawLine(pts[0], pts[1], 2.2f);
            DrawLine(pts[1], pts[2], 2.2f);
            DrawLine(pts[2], pts[0], 2.2f);
        }

        img.GenerateMipmaps();
        return ImageTexture.CreateFromImage(img);
    }
}
