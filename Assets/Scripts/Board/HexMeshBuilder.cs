using System.Collections.Generic;
using UnityEngine;

namespace Catan.Board
{
    /// <summary>Builds a flat-lying pointy-top hexagonal prism mesh (top cap + sides) at runtime.</summary>
    public static class HexMeshBuilder
    {
        private static Mesh _shared;

        /// <summary>A cached unit hex (circumradius 1, height 0.2). Scale the transform to size it.</summary>
        public static Mesh Shared => _shared ??= Build(1f, 0.2f);

        public static Mesh Build(float size, float height)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            var normals = new List<Vector3>();

            // Six corners of a pointy-top hexagon (a corner points up the screen at +z).
            var corners = new Vector3[6];
            for (int i = 0; i < 6; i++)
            {
                float ang = Mathf.Deg2Rad * (60f * i + 30f);
                corners[i] = new Vector3(size * Mathf.Cos(ang), 0f, size * Mathf.Sin(ang));
            }

            float topY = height;

            // --- Top cap (fan from centre), facing +y ---
            int centerTop = verts.Count;
            verts.Add(new Vector3(0f, topY, 0f));
            normals.Add(Vector3.up);
            int firstTopCorner = verts.Count;
            for (int i = 0; i < 6; i++)
            {
                verts.Add(new Vector3(corners[i].x, topY, corners[i].z));
                normals.Add(Vector3.up);
            }
            for (int i = 0; i < 6; i++)
            {
                tris.Add(centerTop);
                tris.Add(firstTopCorner + i);
                tris.Add(firstTopCorner + (i + 1) % 6);
            }

            // --- Sides ---
            for (int i = 0; i < 6; i++)
            {
                Vector3 c0 = corners[i];
                Vector3 c1 = corners[(i + 1) % 6];
                Vector3 outward = ((c0 + c1) * 0.5f).normalized;

                int b = verts.Count;
                verts.Add(new Vector3(c0.x, topY, c0.z));
                verts.Add(new Vector3(c1.x, topY, c1.z));
                verts.Add(new Vector3(c1.x, 0f, c1.z));
                verts.Add(new Vector3(c0.x, 0f, c0.z));
                for (int k = 0; k < 4; k++) normals.Add(outward);

                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 3);
            }

            var mesh = new Mesh { name = "Hex" };
            mesh.SetVertices(verts);
            mesh.SetNormals(normals);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
