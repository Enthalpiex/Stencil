using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Stencil
{
    public sealed class ReferenceMeshData
    {
        public Float3[] Vertices { get; private set; }
        public int[] Triangles { get; private set; }
        public Float2[] UVs { get; private set; }
        public Float3[] Normals { get; private set; }
        public ReferenceSubmeshData[] Submeshes { get; private set; }

        public ReferenceMeshData(Float3[] vertices, int[] triangles)
            : this(vertices, triangles, null, null, null)
        {
        }

        public ReferenceMeshData(Float3[] vertices, int[] triangles, Float2[] uvs, Float3[] normals)
            : this(vertices, triangles, uvs, normals, null)
        {
        }

        public ReferenceMeshData(
            Float3[] vertices,
            int[] triangles,
            Float2[] uvs,
            Float3[] normals,
            ReferenceSubmeshData[] submeshes)
        {
            Vertices = vertices ?? new Float3[0];
            Triangles = triangles ?? new int[0];
            UVs = uvs ?? new Float2[0];
            Normals = normals ?? new Float3[0];
            Submeshes = submeshes ?? new ReferenceSubmeshData[0];
        }

        public bool HasGeometry
        {
            get { return Vertices.Length > 0 && Triangles.Length > 0; }
        }

        public bool HasUVs
        {
            get { return UVs.Length == Vertices.Length && Vertices.Length > 0; }
        }

        public bool HasNormals
        {
            get { return Normals.Length == Vertices.Length && Vertices.Length > 0; }
        }

        public bool HasSubmeshes
        {
            get { return Submeshes.Length > 0; }
        }
    }

    public sealed class ReferenceModelTransform
    {
        public Float3 Position { get; private set; }
        public Float3 RotationEuler { get; private set; }
        public Float3 Scale { get; private set; }

        public ReferenceModelTransform()
        {
            Position = Float3.Zero;
            RotationEuler = Float3.Zero;
            Scale = Float3.One;
        }

        public void SetPosition(Float3 position)
        {
            Position = position;
        }

        public void SetRotation(Float3 rotationEuler)
        {
            RotationEuler = rotationEuler;
        }

        public void SetScale(Float3 scale)
        {
            if (scale.X <= 0f || scale.Y <= 0f || scale.Z <= 0f)
            {
                throw new ArgumentOutOfRangeException("scale", "Scale must be > 0 on all axes.");
            }

            Scale = scale;
        }
    }

    public sealed class ReferenceModel
    {
        public Guid Id { get; private set; }
        public string SourcePath { get; private set; }
        public ReferenceModelFormat Format { get; private set; }
        public float Opacity { get; private set; }
        public bool RenderTextures { get; private set; }
        public bool AffectsPhysics { get; private set; }
        public ReferenceModelTransform Transform { get; private set; }
        public ReferenceMeshData Mesh { get; private set; }
        public ReferenceMaterialDefinition[] Materials { get; private set; }
        public ReferenceDisplayMode DisplayMode { get; private set; }
        public Float4 TintColor { get; private set; }
        public Float4 SliceOutlineColor { get; private set; }
        public float SliceOutlineWidth { get; private set; }
        public ReferenceSliceMode SliceMode { get; private set; }
        public ReferenceSliceSide SliceSide { get; private set; }
        public Float3 SlicePlane1Position { get; private set; }
        public Float3 SlicePlane1RotationEuler { get; private set; }
        public Float3 SlicePlane2Position { get; private set; }
        public Float3 SlicePlane2RotationEuler { get; private set; }
        public Float3 MeshBoundsCenter { get; private set; }
        public Float3 MeshBoundsSize { get; private set; }
        public Float3 PivotOffset { get; private set; }

        public ReferenceModel(string sourcePath, ReferenceModelFormat format, ReferenceMeshData mesh)
            : this(sourcePath, format, mesh, null)
        {
        }

        public ReferenceModel(
            string sourcePath,
            ReferenceModelFormat format,
            ReferenceMeshData mesh,
            ReferenceMaterialDefinition[] materials)
        {
            if (string.IsNullOrWhiteSpace(sourcePath))
            {
                throw new ArgumentException("Path is required.", "sourcePath");
            }

            Id = Guid.NewGuid();
            SourcePath = sourcePath;
            Format = format;
            Opacity = 0.35f;
            RenderTextures = true;
            AffectsPhysics = false;
            Transform = new ReferenceModelTransform();
            Transform.SetScale(new Float3(0.02f, 0.02f, 0.02f));
            Mesh = mesh ?? new ReferenceMeshData(new Float3[0], new int[0]);
            Materials = materials ?? new ReferenceMaterialDefinition[0];
            if (format == ReferenceModelFormat.Stl)
            {
                // STL commonly uses Z-up. Convert its vertices into Unity coordinates
                // once, instead of mixing this correction into editable Euler angles.
                Mesh = ConvertStlMeshToUnityCoordinates(Mesh);
            }
            CalculateMeshBounds(Mesh, out var boundsCenter, out var boundsSize);
            PivotOffset = boundsCenter;
            Mesh = OffsetMeshToPivot(Mesh, boundsCenter);
            MeshBoundsCenter = Float3.Zero;
            MeshBoundsSize = boundsSize;
            DisplayMode = ReferenceDisplayMode.Mixed;
            TintColor = Float4.White;
            SliceOutlineColor = new Float4(1f, 0.42f, 0.08f, 1f);
            SliceOutlineWidth = 0.02f;
            SliceMode = ReferenceSliceMode.All;
            SliceSide = ReferenceSliceSide.Positive;
            SlicePlane1Position = Float3.Zero;
            SlicePlane1RotationEuler = Float3.Zero;
            SlicePlane2Position = Float3.Zero;
            SlicePlane2RotationEuler = new Float3(0f, 180f, 0f);

        }

        private static ReferenceMeshData ConvertStlMeshToUnityCoordinates(ReferenceMeshData mesh)
        {
            if (mesh == null || mesh.Vertices == null || mesh.Vertices.Length == 0)
            {
                return mesh ?? new ReferenceMeshData(new Float3[0], new int[0]);
            }

            var vertices = new Float3[mesh.Vertices.Length];
            for (var i = 0; i < mesh.Vertices.Length; i++)
            {
                var vertex = mesh.Vertices[i];
                // Equivalent to Quaternion.Euler(-90, 0, 0): (x, y, z) -> (x, z, -y).
                vertices[i] = new Float3(vertex.X, vertex.Z, -vertex.Y);
            }

            var triangles = new int[mesh.Triangles.Length];
            Array.Copy(mesh.Triangles, triangles, mesh.Triangles.Length);
            var normals = new Float3[mesh.Normals.Length];
            for (var i = 0; i < mesh.Normals.Length; i++)
            {
                var normal = mesh.Normals[i];
                normals[i] = new Float3(normal.X, normal.Z, -normal.Y);
            }
            return new ReferenceMeshData(vertices, triangles, mesh.UVs, normals, mesh.Submeshes);
        }

        private static void CalculateMeshBounds(ReferenceMeshData mesh, out Float3 center, out Float3 size)
        {
            if (mesh == null || mesh.Vertices == null || mesh.Vertices.Length == 0)
            {
                center = Float3.Zero;
                size = Float3.Zero;
                return;
            }

            var minX = mesh.Vertices[0].X;
            var minY = mesh.Vertices[0].Y;
            var minZ = mesh.Vertices[0].Z;
            var maxX = minX;
            var maxY = minY;
            var maxZ = minZ;

            for (var i = 1; i < mesh.Vertices.Length; i++)
            {
                var v = mesh.Vertices[i];
                if (v.X < minX) minX = v.X;
                if (v.Y < minY) minY = v.Y;
                if (v.Z < minZ) minZ = v.Z;
                if (v.X > maxX) maxX = v.X;
                if (v.Y > maxY) maxY = v.Y;
                if (v.Z > maxZ) maxZ = v.Z;
            }

            center = new Float3((minX + maxX) * 0.5f, (minY + maxY) * 0.5f, (minZ + maxZ) * 0.5f);
            size = new Float3(maxX - minX, maxY - minY, maxZ - minZ);
        }

        private static ReferenceMeshData OffsetMeshToPivot(ReferenceMeshData mesh, Float3 pivotOffset)
        {
            if (mesh == null || mesh.Vertices == null || mesh.Vertices.Length == 0)
            {
                return mesh ?? new ReferenceMeshData(new Float3[0], new int[0]);
            }

            if (Math.Abs(pivotOffset.X) < 1e-6f && Math.Abs(pivotOffset.Y) < 1e-6f && Math.Abs(pivotOffset.Z) < 1e-6f)
            {
                return mesh;
            }

            var vertices = new Float3[mesh.Vertices.Length];
            for (var i = 0; i < mesh.Vertices.Length; i++)
            {
                var vertex = mesh.Vertices[i];
                vertices[i] = new Float3(vertex.X - pivotOffset.X, vertex.Y - pivotOffset.Y, vertex.Z - pivotOffset.Z);
            }

            var triangles = new int[mesh.Triangles.Length];
            Array.Copy(mesh.Triangles, triangles, mesh.Triangles.Length);
            return new ReferenceMeshData(vertices, triangles, mesh.UVs, mesh.Normals, mesh.Submeshes);
        }

        public void SetOpacity(float opacity)
        {
            if (opacity < 0f || opacity > 1f)
            {
                throw new ArgumentOutOfRangeException("opacity", "Opacity must be in [0, 1].");
            }

            Opacity = opacity;
        }

        public void SetTextureRendering(bool enabled)
        {
            RenderTextures = enabled;
        }

        public void SetDisplayMode(ReferenceDisplayMode mode)
        {
            DisplayMode = mode;
        }

        public void SetTintColor(Float4 color)
        {
            if (color.X < 0f || color.X > 1f || color.Y < 0f || color.Y > 1f || color.Z < 0f || color.Z > 1f || color.W < 0f || color.W > 1f)
            {
                throw new ArgumentOutOfRangeException("color", "Tint color channels must be in [0, 1].");
            }

            TintColor = color;
        }

        public void SetSliceOutlineColor(Float4 color)
        {
            if (color.X < 0f || color.X > 1f || color.Y < 0f || color.Y > 1f || color.Z < 0f || color.Z > 1f || color.W < 0f || color.W > 1f)
            {
                throw new ArgumentOutOfRangeException("color", "Slice outline color channels must be in [0, 1].");
            }

            SliceOutlineColor = color;
        }

        public void SetSliceOutlineWidth(float width)
        {
            if (width < 0f)
            {
                throw new ArgumentOutOfRangeException("width", "Slice outline width must be >= 0.");
            }

            SliceOutlineWidth = width;
        }

        public void SetSliceMode(ReferenceSliceMode mode)
        {
            SliceMode = mode;
        }

        public void SetSliceSide(ReferenceSliceSide side)
        {
            SliceSide = side;
        }

        public void SetSlicePlane1(Float3 position, Float3 rotationEuler)
        {
            SlicePlane1Position = position;
            SlicePlane1RotationEuler = rotationEuler;
        }

        public void SetSlicePlane2(Float3 position, Float3 rotationEuler)
        {
            SlicePlane2Position = position;
            SlicePlane2RotationEuler = rotationEuler;
        }
    }

    public sealed class StlMeshImporter
    {
        public ReferenceMeshData Import(string localPath)
        {
            if (string.IsNullOrWhiteSpace(localPath))
            {
                throw new ArgumentException("Path is required.", "localPath");
            }

            using (var stream = File.OpenRead(localPath))
            {
                if (LooksLikeBinaryStl(stream))
                {
                    stream.Position = 0;
                    try
                    {
                        var binaryMesh = ReadBinary(stream);
                        if (binaryMesh.HasGeometry)
                        {
                            return binaryMesh;
                        }
                    }
                    catch (Exception ex)
                    {
                        DebugLog.WriteWarning("Binary STL parse attempt failed; trying ASCII parser. " + ex.Message);
                    }
                }
            }

            var asciiMesh = ReadAscii(localPath);
            if (asciiMesh.HasGeometry)
            {
                return asciiMesh;
            }

            using (var stream = File.OpenRead(localPath))
            {
                try
                {
                    return ReadBinary(stream);
                }
                catch (Exception ex)
                {
                    DebugLog.WriteWarning("Binary STL parser fallback failed; using ASCII result. " + ex.Message);
                    return asciiMesh;
                }
            }
        }

        private static bool LooksLikeBinaryStl(Stream stream)
        {
            if (!stream.CanSeek || stream.Length < 84)
            {
                return false;
            }

            stream.Position = 80;
            var countBytes = new byte[4];
            var read = stream.Read(countBytes, 0, 4);
            if (read != 4)
            {
                return false;
            }

            var triCount = BitConverter.ToUInt32(countBytes, 0);
            var expectedLength = 84L + ((long)triCount * 50L);
            if (expectedLength == stream.Length)
            {
                return true;
            }

            return stream.Length > 84;
        }

        private static ReferenceMeshData ReadBinary(Stream stream)
        {
            List<Float3> vertices;
            List<int> triangles;

            using (var reader = new BinaryReader(stream))
            {
                reader.ReadBytes(80);
                var triangleCount = reader.ReadUInt32();
                var estimatedVertexCount = triangleCount > int.MaxValue / 3 ? int.MaxValue : (int)(triangleCount * 3);
                vertices = new List<Float3>(estimatedVertexCount);
                triangles = new List<int>(estimatedVertexCount);

                for (var i = 0; i < triangleCount; i++)
                {
                    reader.ReadSingle();
                    reader.ReadSingle();
                    reader.ReadSingle();

                    for (var v = 0; v < 3; v++)
                    {
                        var x = reader.ReadSingle();
                        var y = reader.ReadSingle();
                        var z = reader.ReadSingle();
                        vertices.Add(new Float3(x, y, z));
                        triangles.Add(vertices.Count - 1);
                    }

                    reader.ReadUInt16();
                }
            }

            return new ReferenceMeshData(vertices.ToArray(), triangles.ToArray());
        }

        private static ReferenceMeshData ReadAscii(string path)
        {
            var vertices = new List<Float3>();
            var triangles = new List<int>();
            var triVertices = new List<Float3>(3);

            using (var reader = new StreamReader(path))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    line = line.Trim();
                    if (!line.StartsWith("vertex ", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var vertex = ParseAsciiVertex(line);
                    triVertices.Add(vertex);
                    if (triVertices.Count == 3)
                    {
                        vertices.Add(triVertices[0]);
                        triangles.Add(vertices.Count - 1);
                        vertices.Add(triVertices[1]);
                        triangles.Add(vertices.Count - 1);
                        vertices.Add(triVertices[2]);
                        triangles.Add(vertices.Count - 1);
                        triVertices.Clear();
                    }
                }
            }

            return new ReferenceMeshData(vertices.ToArray(), triangles.ToArray());
        }

        private static Float3 ParseAsciiVertex(string line)
        {
            var parts = line.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 4)
            {
                throw new FormatException("Invalid STL vertex line: " + line);
            }

            return new Float3(
                ParseFloat(parts[1]),
                ParseFloat(parts[2]),
                ParseFloat(parts[3]));
        }

        private static float ParseFloat(string input)
        {
            return float.Parse(input, NumberStyles.Float, CultureInfo.InvariantCulture);
        }
    }

    public sealed class ReferenceModelImporter
    {
        private static readonly IDictionary<string, ReferenceModelFormat> ExtensionMap =
            new Dictionary<string, ReferenceModelFormat>(StringComparer.OrdinalIgnoreCase)
            {
                { ".obj", ReferenceModelFormat.Obj },
                { ".fbx", ReferenceModelFormat.Fbx },
                { ".dae", ReferenceModelFormat.Dae },
                { ".stl", ReferenceModelFormat.Stl }
            };

        private sealed class ObjImportResult
        {
            public ReferenceMeshData Mesh;
            public ReferenceMaterialDefinition[] Materials;
        }

        private sealed class ObjMeshImporter
        {
            private struct FaceVertex
            {
                public int VertexIndex;
                public int UVIndex;
                public int NormalIndex;
            }

            private sealed class MaterialBuilder
            {
                public string Name;
                public Float3 DiffuseColor = Float3.One;
                public bool HasExplicitDiffuseColor;
                public string DiffuseTexturePath;
                public float Opacity = 1f;

                public ReferenceMaterialDefinition Build()
                {
                    return new ReferenceMaterialDefinition(
                        Name,
                        DiffuseColor,
                        HasExplicitDiffuseColor,
                        DiffuseTexturePath,
                        Opacity);
                }
            }

            private sealed class ComponentBucket
            {
                public string MaterialName;
                public string ComponentName;
                public List<int> Triangles = new List<int>();
            }

            private sealed class SubmeshBuilder
            {
                public string MaterialName;
                public string DiffuseTextureOverridePath;
                public List<int> Triangles = new List<int>();
                public List<string> ComponentNames = new List<string>();
            }

            public ObjImportResult Import(string localPath)
            {
                var rawVertices = new List<Float3>();
                var rawUVs = new List<Float2>();
                var rawNormals = new List<Float3>();
                var outVertices = new List<Float3>();
                var outUVs = new List<Float2>();
                var outNormals = new List<Float3>();
                var outTriangles = new List<int>();
                var componentBuckets = new Dictionary<string, ComponentBucket>(StringComparer.Ordinal);
                var componentOrder = new List<string>();
                var submeshOrder = new List<string>();
                var seenMaterials = new HashSet<string>(StringComparer.Ordinal);
                var materialDefinitions = new Dictionary<string, ReferenceMaterialDefinition>(StringComparer.Ordinal);
                var materialOrder = new List<string>();
                var currentMaterial = string.Empty;
                var currentGroup = string.Empty;
                var hasUVs = false;
                var hasNormals = false;

                using (var reader = new StreamReader(localPath))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        string directive;
                        string value;
                        if (!TryReadDirective(line, out directive, out value))
                        {
                            continue;
                        }

                        if (string.Equals(directive, "v", StringComparison.OrdinalIgnoreCase))
                        {
                            var parts = SplitArguments(value);
                            if (parts.Length >= 3)
                            {
                                rawVertices.Add(new Float3(
                                    ParseObjFloat(parts[0]),
                                    ParseObjFloat(parts[1]),
                                    ParseObjFloat(parts[2])));
                            }
                            continue;
                        }

                        if (string.Equals(directive, "vt", StringComparison.OrdinalIgnoreCase))
                        {
                            var parts = SplitArguments(value);
                            if (parts.Length >= 2)
                            {
                                rawUVs.Add(new Float2(ParseObjFloat(parts[0]), ParseObjFloat(parts[1])));
                            }
                            continue;
                        }

                        if (string.Equals(directive, "vn", StringComparison.OrdinalIgnoreCase))
                        {
                            var parts = SplitArguments(value);
                            if (parts.Length >= 3)
                            {
                                rawNormals.Add(new Float3(
                                    ParseObjFloat(parts[0]),
                                    ParseObjFloat(parts[1]),
                                    ParseObjFloat(parts[2])));
                            }
                            continue;
                        }

                        if (string.Equals(directive, "mtllib", StringComparison.OrdinalIgnoreCase))
                        {
                            ParseMaterialLibraries(
                                localPath,
                                value,
                                materialDefinitions,
                                materialOrder);
                            continue;
                        }

                        if (string.Equals(directive, "usemtl", StringComparison.OrdinalIgnoreCase))
                        {
                            currentMaterial = Unquote(value.Trim());
                            continue;
                        }

                        if (string.Equals(directive, "g", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(directive, "o", StringComparison.OrdinalIgnoreCase))
                        {
                            currentGroup = Unquote(value.Trim());
                            continue;
                        }

                        if (!string.Equals(directive, "f", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        var faceParts = SplitArguments(value);
                        if (faceParts.Length < 3)
                        {
                            continue;
                        }

                        var face = new List<FaceVertex>(faceParts.Length);
                        for (var i = 0; i < faceParts.Length; i++)
                        {
                            if (faceParts[i].StartsWith("#", StringComparison.Ordinal))
                            {
                                break;
                            }

                            var fv = ParseFaceVertex(
                                faceParts[i],
                                rawVertices.Count,
                                rawUVs.Count,
                                rawNormals.Count);
                            if (fv.VertexIndex < 0 || fv.VertexIndex >= rawVertices.Count)
                            {
                                face.Clear();
                                break;
                            }

                            face.Add(fv);
                        }

                        if (face.Count < 3)
                        {
                            continue;
                        }

                        if (seenMaterials.Add(currentMaterial))
                        {
                            submeshOrder.Add(currentMaterial);
                        }

                        var componentName = string.IsNullOrWhiteSpace(currentGroup)
                            ? "<ungrouped>"
                            : currentGroup;
                        var componentKey = currentMaterial + "\u001f" + componentName;
                        ComponentBucket componentBucket;
                        if (!componentBuckets.TryGetValue(componentKey, out componentBucket))
                        {
                            componentBucket = new ComponentBucket
                            {
                                MaterialName = currentMaterial,
                                ComponentName = componentName
                            };
                            componentBuckets[componentKey] = componentBucket;
                            componentOrder.Add(componentKey);
                        }

                        // OBJ has independent position/UV/normal indices. Expanding every
                        // face corner gives Unity one aligned index stream without losing seams.
                        for (var i = 1; i + 1 < face.Count; i++)
                        {
                            AddFaceVertex(
                                face[0],
                                rawVertices,
                                rawUVs,
                                rawNormals,
                                outVertices,
                                outUVs,
                                outNormals,
                                outTriangles,
                                componentBucket.Triangles,
                                ref hasUVs,
                                ref hasNormals);
                            AddFaceVertex(
                                face[i],
                                rawVertices,
                                rawUVs,
                                rawNormals,
                                outVertices,
                                outUVs,
                                outNormals,
                                outTriangles,
                                componentBucket.Triangles,
                                ref hasUVs,
                                ref hasNormals);
                            AddFaceVertex(
                                face[i + 1],
                                rawVertices,
                                rawUVs,
                                rawNormals,
                                outVertices,
                                outUVs,
                                outNormals,
                                outTriangles,
                                componentBucket.Triangles,
                                ref hasUVs,
                                ref hasNormals);
                            AlignTriangleWindingToNormals(
                                outVertices,
                                outNormals,
                                outTriangles,
                                componentBucket.Triangles);
                        }
                    }
                }

                for (var i = 0; i < submeshOrder.Count; i++)
                {
                    var materialName = submeshOrder[i];
                    if (!materialDefinitions.ContainsKey(materialName))
                    {
                        materialDefinitions[materialName] =
                            new ReferenceMaterialDefinition(
                                materialName,
                                Float3.One,
                                false,
                                null,
                                1f);
                        materialOrder.Add(materialName);
                    }
                }

                var materials = new ReferenceMaterialDefinition[materialOrder.Count];
                for (var i = 0; i < materialOrder.Count; i++)
                {
                    materials[i] = materialDefinitions[materialOrder[i]];
                }
                if (materials.Length == 1 && string.IsNullOrWhiteSpace(materials[0].DiffuseTexturePath))
                {
                    var fallbackTexture = FindFallbackTexture(localPath);
                    if (fallbackTexture != null)
                    {
                        materials[0] = new ReferenceMaterialDefinition(
                            materials[0].Name,
                            materials[0].DiffuseColor,
                            materials[0].HasExplicitDiffuseColor,
                            fallbackTexture,
                            materials[0].Opacity);
                    }
                }

                var mergedSubmeshes = new Dictionary<string, SubmeshBuilder>(StringComparer.Ordinal);
                var mergedSubmeshOrder = new List<string>();
                for (var i = 0; i < componentOrder.Count; i++)
                {
                    var component = componentBuckets[componentOrder[i]];
                    string overridePath = null;
                    var mergeKey = component.MaterialName;
                    SubmeshBuilder builder;
                    if (!mergedSubmeshes.TryGetValue(mergeKey, out builder))
                    {
                        builder = new SubmeshBuilder
                        {
                            MaterialName = component.MaterialName,
                            DiffuseTextureOverridePath = overridePath
                        };
                        mergedSubmeshes[mergeKey] = builder;
                        mergedSubmeshOrder.Add(mergeKey);
                    }
                    builder.Triangles.AddRange(component.Triangles);
                    if (!builder.ComponentNames.Contains(component.ComponentName))
                    {
                        builder.ComponentNames.Add(component.ComponentName);
                    }

                }

                var submeshes = new ReferenceSubmeshData[mergedSubmeshOrder.Count];
                for (var i = 0; i < mergedSubmeshOrder.Count; i++)
                {
                    var builder = mergedSubmeshes[mergedSubmeshOrder[i]];
                    submeshes[i] = new ReferenceSubmeshData(
                        builder.MaterialName,
                        builder.Triangles.ToArray(),
                        builder.ComponentNames.ToArray(),
                        builder.DiffuseTextureOverridePath);
                }

                var mesh = new ReferenceMeshData(
                    outVertices.ToArray(),
                    outTriangles.ToArray(),
                    hasUVs ? outUVs.ToArray() : null,
                    hasNormals ? outNormals.ToArray() : null,
                    submeshes);

                return new ObjImportResult { Mesh = mesh, Materials = materials };
            }

            private static FaceVertex ParseFaceVertex(
                string token,
                int vertexCount,
                int uvCount,
                int normalCount)
            {
                var parts = token.Split('/');
                var vertexIndex = parts.Length > 0 ? ParseObjIndex(parts[0], vertexCount) : -1;
                var uvIndex = parts.Length > 1 && parts[1].Length > 0 ? ParseObjIndex(parts[1], uvCount) : -1;
                var normalIndex = parts.Length > 2 && parts[2].Length > 0 ? ParseObjIndex(parts[2], normalCount) : -1;

                return new FaceVertex
                {
                    VertexIndex = vertexIndex,
                    UVIndex = uvIndex,
                    NormalIndex = normalIndex
                };
            }

            private static int ParseObjIndex(string value, int count)
            {
                int index;
                if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out index) || index == 0)
                {
                    return -1;
                }

                return index > 0 ? index - 1 : count + index;
            }

            private static void AddFaceVertex(
                FaceVertex fv,
                IList<Float3> rawVertices,
                IList<Float2> rawUVs,
                IList<Float3> rawNormals,
                IList<Float3> outVertices,
                IList<Float2> outUVs,
                IList<Float3> outNormals,
                IList<int> outTriangles,
                IList<int> materialTriangles,
                ref bool hasUVs,
                ref bool hasNormals)
            {
                outVertices.Add(rawVertices[fv.VertexIndex]);
                outUVs.Add(fv.UVIndex >= 0 && fv.UVIndex < rawUVs.Count
                    ? rawUVs[fv.UVIndex]
                    : new Float2(0f, 0f));
                outNormals.Add(fv.NormalIndex >= 0 && fv.NormalIndex < rawNormals.Count
                    ? rawNormals[fv.NormalIndex]
                    : Float3.Zero);

                if (fv.UVIndex >= 0 && fv.UVIndex < rawUVs.Count)
                {
                    hasUVs = true;
                }
                if (fv.NormalIndex >= 0 && fv.NormalIndex < rawNormals.Count)
                {
                    hasNormals = true;
                }

                var outputIndex = outVertices.Count - 1;
                outTriangles.Add(outputIndex);
                materialTriangles.Add(outputIndex);
            }

            private static void AlignTriangleWindingToNormals(
                IList<Float3> vertices,
                IList<Float3> normals,
                IList<int> triangles,
                IList<int> materialTriangles)
            {
                if (vertices.Count < 3 || normals.Count != vertices.Count || triangles.Count < 3)
                {
                    return;
                }

                var a = vertices[vertices.Count - 3];
                var b = vertices[vertices.Count - 2];
                var c = vertices[vertices.Count - 1];
                var ab = new Float3(b.X - a.X, b.Y - a.Y, b.Z - a.Z);
                var ac = new Float3(c.X - a.X, c.Y - a.Y, c.Z - a.Z);
                var faceNormal = new Float3(
                    ab.Y * ac.Z - ab.Z * ac.Y,
                    ab.Z * ac.X - ab.X * ac.Z,
                    ab.X * ac.Y - ab.Y * ac.X);
                var na = normals[normals.Count - 3];
                var nb = normals[normals.Count - 2];
                var nc = normals[normals.Count - 1];
                var importedNormal = new Float3(
                    na.X + nb.X + nc.X,
                    na.Y + nb.Y + nc.Y,
                    na.Z + nb.Z + nc.Z);
                var dot = faceNormal.X * importedNormal.X +
                          faceNormal.Y * importedNormal.Y +
                          faceNormal.Z * importedNormal.Z;

                if (dot >= 0f || Math.Abs(dot) < 1e-12f)
                {
                    return;
                }

                var triangleCount = triangles.Count;
                var swap = triangles[triangleCount - 2];
                triangles[triangleCount - 2] = triangles[triangleCount - 1];
                triangles[triangleCount - 1] = swap;

                if (materialTriangles != null && materialTriangles.Count >= 3)
                {
                    var materialCount = materialTriangles.Count;
                    swap = materialTriangles[materialCount - 2];
                    materialTriangles[materialCount - 2] = materialTriangles[materialCount - 1];
                    materialTriangles[materialCount - 1] = swap;
                }
            }

            private static void ParseMaterialLibraries(
                string objPath,
                string value,
                IDictionary<string, ReferenceMaterialDefinition> definitions,
                IList<string> materialOrder)
            {
                var objDirectory = Path.GetDirectoryName(objPath) ?? string.Empty;
                var combinedCandidate = ResolveRelativePath(objDirectory, Unquote(value.Trim()));
                if (File.Exists(combinedCandidate))
                {
                    ParseMtlFile(combinedCandidate, definitions, materialOrder);
                    return;
                }

                var names = TokenizeArguments(value);
                for (var i = 0; i < names.Count; i++)
                {
                    var candidate = ResolveRelativePath(objDirectory, names[i]);
                    if (File.Exists(candidate))
                    {
                        ParseMtlFile(candidate, definitions, materialOrder);
                    }
                    else
                    {
                        DebugLog.WriteWarning("OBJ material library not found: " + candidate);
                    }
                }
            }

            private static void ParseMtlFile(
                string mtlPath,
                IDictionary<string, ReferenceMaterialDefinition> definitions,
                IList<string> materialOrder)
            {
                MaterialBuilder current = null;
                var mtlDirectory = Path.GetDirectoryName(mtlPath) ?? string.Empty;

                using (var reader = new StreamReader(mtlPath))
                {
                    string line;
                    while ((line = reader.ReadLine()) != null)
                    {
                        string directive;
                        string value;
                        if (!TryReadDirective(line, out directive, out value))
                        {
                            continue;
                        }

                        if (string.Equals(directive, "newmtl", StringComparison.OrdinalIgnoreCase))
                        {
                            StoreMaterial(current, definitions, materialOrder);
                            current = new MaterialBuilder { Name = Unquote(value.Trim()) };
                            continue;
                        }

                        if (current == null)
                        {
                            continue;
                        }

                        if (string.Equals(directive, "Kd", StringComparison.OrdinalIgnoreCase))
                        {
                            var parts = SplitArguments(value);
                            if (parts.Length >= 3)
                            {
                                current.DiffuseColor = new Float3(
                                    ParseObjFloat(parts[0]),
                                    ParseObjFloat(parts[1]),
                                    ParseObjFloat(parts[2]));
                                current.HasExplicitDiffuseColor = true;
                            }
                        }
                        else if (string.Equals(directive, "d", StringComparison.OrdinalIgnoreCase))
                        {
                            var parts = SplitArguments(value);
                            if (parts.Length > 0)
                            {
                                current.Opacity = Clamp01(ParseObjFloat(parts[0]));
                            }
                        }
                        else if (string.Equals(directive, "Tr", StringComparison.OrdinalIgnoreCase))
                        {
                            var parts = SplitArguments(value);
                            if (parts.Length > 0)
                            {
                                current.Opacity = 1f - Clamp01(ParseObjFloat(parts[0]));
                            }
                        }
                        else if (string.Equals(directive, "map_Kd", StringComparison.OrdinalIgnoreCase))
                        {
                            var mapName = ExtractMapFileName(value);
                            if (!string.IsNullOrWhiteSpace(mapName))
                            {
                                current.DiffuseTexturePath = ResolveRelativePath(mtlDirectory, mapName);
                            }
                        }
                    }
                }

                StoreMaterial(current, definitions, materialOrder);
            }

            private static void StoreMaterial(
                MaterialBuilder builder,
                IDictionary<string, ReferenceMaterialDefinition> definitions,
                IList<string> materialOrder)
            {
                if (builder == null || string.IsNullOrWhiteSpace(builder.Name))
                {
                    return;
                }

                if (!definitions.ContainsKey(builder.Name))
                {
                    materialOrder.Add(builder.Name);
                }
                definitions[builder.Name] = builder.Build();
            }

            private static string ExtractMapFileName(string value)
            {
                var tokens = TokenizeArguments(value);
                var index = 0;
                while (index < tokens.Count && tokens[index].StartsWith("-", StringComparison.Ordinal))
                {
                    var option = tokens[index].ToLowerInvariant();
                    index++;
                    if (option == "-o" || option == "-s" || option == "-t")
                    {
                        var numericValues = 0;
                        float ignored;
                        while (numericValues < 3 &&
                               index < tokens.Count &&
                               float.TryParse(tokens[index], NumberStyles.Float, CultureInfo.InvariantCulture, out ignored))
                        {
                            index++;
                            numericValues++;
                        }
                    }
                    else
                    {
                        var valuesToSkip = option == "-mm" ? 2 : 1;
                        while (valuesToSkip > 0 && index < tokens.Count)
                        {
                            index++;
                            valuesToSkip--;
                        }
                    }
                }

                if (index >= tokens.Count)
                {
                    return string.Empty;
                }

                var result = tokens[index];
                for (var i = index + 1; i < tokens.Count; i++)
                {
                    result += " " + tokens[i];
                }
                return result;
            }

            private static string FindFallbackTexture(string objPath)
            {
                var directory = Path.GetDirectoryName(objPath) ?? string.Empty;
                var stem = Path.GetFileNameWithoutExtension(objPath);
                var candidates = new[]
                {
                    stem + "_diffuse.png",
                    stem + "_diff.png",
                    stem + ".png",
                    stem + "_diffuse.jpg",
                    stem + "_diff.jpg",
                    stem + ".jpg",
                    stem + "_diffuse.jpeg",
                    stem + "_diff.jpeg",
                    stem + ".jpeg"
                };

                for (var i = 0; i < candidates.Length; i++)
                {
                    var candidate = Path.Combine(directory, candidates[i]);
                    if (File.Exists(candidate))
                    {
                        return Path.GetFullPath(candidate);
                    }
                }

                return null;
            }

            private static bool TryReadDirective(string line, out string directive, out string value)
            {
                directive = string.Empty;
                value = string.Empty;
                if (line == null)
                {
                    return false;
                }

                var trimmed = line.Trim();
                if (trimmed.Length == 0 || trimmed.StartsWith("#", StringComparison.Ordinal))
                {
                    return false;
                }

                var separator = -1;
                for (var i = 0; i < trimmed.Length; i++)
                {
                    if (char.IsWhiteSpace(trimmed[i]))
                    {
                        separator = i;
                        break;
                    }
                }

                if (separator < 0)
                {
                    directive = trimmed;
                    return true;
                }

                directive = trimmed.Substring(0, separator);
                value = trimmed.Substring(separator + 1).Trim();
                return true;
            }

            private static string[] SplitArguments(string value)
            {
                return value.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            }

            private static List<string> TokenizeArguments(string value)
            {
                var tokens = new List<string>();
                if (string.IsNullOrWhiteSpace(value))
                {
                    return tokens;
                }

                var current = new System.Text.StringBuilder();
                var quote = '\0';
                for (var i = 0; i < value.Length; i++)
                {
                    var c = value[i];
                    if (quote != '\0')
                    {
                        if (c == quote)
                        {
                            quote = '\0';
                        }
                        else
                        {
                            current.Append(c);
                        }
                    }
                    else if (c == '"' || c == '\'')
                    {
                        quote = c;
                    }
                    else if (char.IsWhiteSpace(c))
                    {
                        if (current.Length > 0)
                        {
                            tokens.Add(current.ToString());
                            current.Length = 0;
                        }
                    }
                    else
                    {
                        current.Append(c);
                    }
                }

                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                }
                return tokens;
            }

            private static string ResolveRelativePath(string directory, string path)
            {
                var normalized = Unquote(path.Trim())
                    .Replace('/', Path.DirectorySeparatorChar)
                    .Replace('\\', Path.DirectorySeparatorChar);
                return Path.GetFullPath(Path.IsPathRooted(normalized)
                    ? normalized
                    : Path.Combine(directory, normalized));
            }

            private static string Unquote(string value)
            {
                if (value != null && value.Length >= 2 &&
                    ((value[0] == '"' && value[value.Length - 1] == '"') ||
                     (value[0] == '\'' && value[value.Length - 1] == '\'')))
                {
                    return value.Substring(1, value.Length - 2);
                }
                return value ?? string.Empty;
            }

            private static float Clamp01(float value)
            {
                return value < 0f ? 0f : (value > 1f ? 1f : value);
            }

            private static float ParseObjFloat(string value)
            {
                return float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
            }
        }

        public ReferenceModel Import(string localPath)
        {
            if (string.IsNullOrWhiteSpace(localPath))
            {
                throw new ArgumentException("Path is required.", "localPath");
            }

            if (!File.Exists(localPath))
            {
                throw new FileNotFoundException("Model file not found.", localPath);
            }

            var importTotalWatch = System.Diagnostics.Stopwatch.StartNew();
            long fileBytes = 0;
            try
            {
                fileBytes = new FileInfo(localPath).Length;
            }
            catch
            {
                fileBytes = 0;
            }

            DebugLog.Write(
                "Import begin file=" + Path.GetFileName(localPath) +
                " path=" + localPath +
                " bytes=" + fileBytes);

            var ext = Path.GetExtension(localPath);
            ReferenceModelFormat format;
            if (!ExtensionMap.TryGetValue(ext, out format))
            {
                throw new NotSupportedException("Unsupported model format: " + ext);
            }

            DebugLog.Write("Import detected format=" + format + " ext=" + ext + " file=" + Path.GetFileName(localPath));

            ReferenceMeshData mesh;
            ReferenceMaterialDefinition[] materials = new ReferenceMaterialDefinition[0];
            var parseWatch = System.Diagnostics.Stopwatch.StartNew();
            try
            {
                switch (format)
                {
                    case ReferenceModelFormat.Stl:
                        mesh = new StlMeshImporter().Import(localPath);
                        break;
                    case ReferenceModelFormat.Obj:
                        var objResult = new ObjMeshImporter().Import(localPath);
                        mesh = objResult.Mesh;
                        materials = objResult.Materials ?? new ReferenceMaterialDefinition[0];
                        break;
                    case ReferenceModelFormat.Fbx:
                    case ReferenceModelFormat.Dae:
                        throw new NotSupportedException(
                            "FBX/DAE import is not implemented in this build yet. Please convert to STL or OBJ.");
                    default:
                        throw new NotSupportedException("Unsupported model format: " + ext);
                }
            }
            catch (Exception ex)
            {
                parseWatch.Stop();
                importTotalWatch.Stop();
                DebugLog.WriteError(
                    "Import failed file=" + Path.GetFileName(localPath) +
                    " format=" + format +
                    " parseMs=" + parseWatch.ElapsedMilliseconds +
                    " totalMs=" + importTotalWatch.ElapsedMilliseconds +
                    " error=" + ex.Message);
                throw;
            }
            parseWatch.Stop();

            if (!mesh.HasGeometry)
            {
                throw new InvalidDataException("No mesh geometry found in file: " + Path.GetFileName(localPath));
            }

            var model = new ReferenceModel(localPath, format, mesh, materials);
            importTotalWatch.Stop();

            var vertexCount = mesh.Vertices != null ? mesh.Vertices.Length : 0;
            var triangleCount = mesh.Triangles != null ? mesh.Triangles.Length / 3 : 0;
            DebugLog.Write(
                "Import parsed file=" + Path.GetFileName(localPath) +
                " format=" + format +
                " v=" + vertexCount +
                " t=" + triangleCount +
                " uv=" + mesh.HasUVs +
                " n=" + mesh.HasNormals +
                " submeshes=" + mesh.Submeshes.Length +
                " materials=" + materials.Length +
                " parseMs=" + parseWatch.ElapsedMilliseconds +
                " totalMs=" + importTotalWatch.ElapsedMilliseconds);

            return model;
        }
    }

    public sealed class EditorReferenceModelService
    {
        private readonly List<ReferenceModel> _models;

        public event Action<ReferenceModel> ModelAdded;
        public event Action<Guid> ModelRemoved;
        public event Action<ReferenceModel> ModelUpdated;

        public EditorReferenceModelService()
        {
            _models = new List<ReferenceModel>();
        }

        public IReadOnlyList<ReferenceModel> Models
        {
            get { return _models.AsReadOnly(); }
        }

        public ReferenceModel AddModel(string localPath)
        {
            return AddModel(localPath, null);
        }

        public ReferenceModel AddModel(string localPath, Action<ReferenceModel> initializeBeforeAdding)
        {
            var importWatch = System.Diagnostics.Stopwatch.StartNew();
            var importer = new ReferenceModelImporter();
            var model = importer.Import(localPath);
            importWatch.Stop();

            if (initializeBeforeAdding != null)
            {
                initializeBeforeAdding(model);
            }

            _models.Add(model);
            if (ModelAdded != null)
            {
                ModelAdded(model);
            }

            var vertexCount = model.Mesh != null && model.Mesh.Vertices != null ? model.Mesh.Vertices.Length : 0;
            var triangleCount = model.Mesh != null && model.Mesh.Triangles != null ? model.Mesh.Triangles.Length / 3 : 0;
            DebugLog.Write(
                "Import model=" + model.Id +
                " file=" + Path.GetFileName(localPath) +
                " format=" + model.Format +
                " v=" + vertexCount +
                " t=" + triangleCount +
                " importMs=" + importWatch.ElapsedMilliseconds);

            return model;
        }

        public bool RemoveModel(Guid id)
        {
            var model = _models.Find(m => m.Id == id);
            if (model == null)
            {
                return false;
            }

            var removed = _models.Remove(model);
            if (removed && ModelRemoved != null)
            {
                ModelRemoved(id);
            }

            return removed;
        }

        public int RemoveAllModels()
        {
            var ids = new List<Guid>();
            for (var i = 0; i < _models.Count; i++)
            {
                ids.Add(_models[i].Id);
            }

            _models.Clear();

            for (var i = 0; i < ids.Count; i++)
            {
                if (ModelRemoved != null)
                {
                    ModelRemoved(ids[i]);
                }
            }

            return ids.Count;
        }

        public void SetOpacity(Guid id, float opacity)
        {
            var model = GetModelOrThrow(id);
            model.SetOpacity(opacity);
            NotifyUpdated(model);
        }

        public void SetTextureRendering(Guid id, bool enabled)
        {
            var model = GetModelOrThrow(id);
            model.SetTextureRendering(enabled);
            NotifyUpdated(model);
        }

        public void Move(Guid id, Float3 position)
        {
            var model = GetModelOrThrow(id);
            model.Transform.SetPosition(position);
            NotifyUpdated(model);
        }

        public void Rotate(Guid id, Float3 rotationEuler)
        {
            var model = GetModelOrThrow(id);
            model.Transform.SetRotation(rotationEuler);
            NotifyUpdated(model);
        }

        public void Scale(Guid id, Float3 scale)
        {
            var model = GetModelOrThrow(id);
            model.Transform.SetScale(scale);
            NotifyUpdated(model);
        }

        private static Float3 CalculateWorldCenter(Float3 position, Float3 rotationEuler, Float3 scale, Float3 localCenter)
        {
            return position;
        }

        private static Float3 CalculatePositionForWorldCenter(Float3 worldCenter, Float3 rotationEuler, Float3 scale, Float3 localCenter)
        {
            return worldCenter;
        }

        public void SetDisplayMode(Guid id, ReferenceDisplayMode mode)
        {
            var model = GetModelOrThrow(id);
            model.SetDisplayMode(mode);
            NotifyUpdated(model);
        }

        public void SetTintColor(Guid id, Float4 color)
        {
            var model = GetModelOrThrow(id);
            model.SetTintColor(color);
            NotifyUpdated(model);
        }

        public void SetSliceMode(Guid id, ReferenceSliceMode mode)
        {
            var model = GetModelOrThrow(id);
            model.SetSliceMode(mode);
            NotifyUpdated(model);
        }

        public void SetSliceSide(Guid id, ReferenceSliceSide side)
        {
            var model = GetModelOrThrow(id);
            model.SetSliceSide(side);
            NotifyUpdated(model);
        }

        public void SetSlicePlane1(Guid id, Float3 position, Float3 rotationEuler)
        {
            var model = GetModelOrThrow(id);
            model.SetSlicePlane1(position, rotationEuler);
            NotifyUpdated(model);
        }

        public void SetSlicePlane2(Guid id, Float3 position, Float3 rotationEuler)
        {
            var model = GetModelOrThrow(id);
            model.SetSlicePlane2(position, rotationEuler);
            NotifyUpdated(model);
        }

        public void SetSliceOutlineColor(Guid id, Float4 color)
        {
            var model = GetModelOrThrow(id);
            model.SetSliceOutlineColor(color);
            NotifyUpdated(model);
        }

        public void SetSliceOutlineWidth(Guid id, float width)
        {
            var model = GetModelOrThrow(id);
            model.SetSliceOutlineWidth(width);
            NotifyUpdated(model);
        }

        private ReferenceModel GetModelOrThrow(Guid id)
        {
            var model = _models.Find(m => m.Id == id);
            if (model == null)
            {
                throw new KeyNotFoundException("Reference model not found: " + id);
            }

            return model;
        }

        private void NotifyUpdated(ReferenceModel model)
        {
            if (ModelUpdated != null)
            {
                ModelUpdated(model);
            }
        }
    }

    public static class ModAssets
    {
        public const string ToolbarIconPng = "StencilToolbar.png";
        public const string AppIconIco = "Stencil.ico";

        public static string[] GetToolbarIconCandidatePaths()
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            return new[]
            {
                Path.Combine(baseDir, "GameData", "Stencil", "Resources", ToolbarIconPng),
                Path.Combine(baseDir, "..", "GameData", "Stencil", "Resources", ToolbarIconPng),
                Path.Combine(baseDir, "GameData", "Stencil", ToolbarIconPng),
                Path.Combine(baseDir, "..", "GameData", "Stencil", ToolbarIconPng),
                Path.Combine(baseDir, ToolbarIconPng),
                Path.Combine(GetModelScanFolderPath(), ToolbarIconPng)
            };
        }

        public static string GetModelScanFolderPath()
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var kspRoot = baseDir;

            var folderName = new DirectoryInfo(baseDir).Name;
            if (string.Equals(folderName, "KSP_x64_Data", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(folderName, "KSP_Data", StringComparison.OrdinalIgnoreCase))
            {
                var parent = Directory.GetParent(baseDir);
                if (parent != null)
                {
                    kspRoot = parent.FullName;
                }
            }

            return Path.Combine(kspRoot, "Stencil");
        }

        public static string GetPluginDataFolderPath()
        {
            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var kspRoot = baseDir;

            var folderName = new DirectoryInfo(baseDir).Name;
            if (string.Equals(folderName, "KSP_x64_Data", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(folderName, "KSP_Data", StringComparison.OrdinalIgnoreCase))
            {
                var parent = Directory.GetParent(baseDir);
                if (parent != null)
                {
                    kspRoot = parent.FullName;
                }
            }

            return Path.Combine(kspRoot, "GameData", "Stencil", "PluginData", "Stencil");
        }
    }

    public sealed class ReferenceModelPersistenceService
    {
        private const int FormatVersion = 1;

        public string GetVesselConfigPath(string vesselKey)
        {
            if (string.IsNullOrWhiteSpace(vesselKey))
            {
                throw new ArgumentException("Vessel key is required.", "vesselKey");
            }

            return Path.Combine(ModAssets.GetPluginDataFolderPath(), "Vessels", vesselKey + ".cfg");
        }

        public void SaveForVessel(string vesselKey, IReadOnlyList<ReferenceModel> models)
        {
            if (string.IsNullOrWhiteSpace(vesselKey))
            {
                return;
            }

            var folder = Path.GetDirectoryName(GetVesselConfigPath(vesselKey));
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }

            var root = new ConfigNode("STENCIL_REFERENCE_MODELS");
            root.AddValue("version", FormatVersion.ToString(CultureInfo.InvariantCulture));
            root.AddValue("vesselKey", vesselKey);
            root.AddValue("savedUtc", DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture));

            if (models != null)
            {
                for (var i = 0; i < models.Count; i++)
                {
                    var model = models[i];
                    if (model == null)
                    {
                        continue;
                    }

                    root.AddNode(ToConfigNode(model));
                }
            }

            root.Save(GetVesselConfigPath(vesselKey));
            DebugLog.Write("Saved reference models for vessel=" + vesselKey + " count=" + (models == null ? 0 : models.Count));
        }

        public int LoadForVessel(string vesselKey, EditorReferenceModelService service)
        {
            if (string.IsNullOrWhiteSpace(vesselKey) || service == null)
            {
                return 0;
            }

            var path = GetVesselConfigPath(vesselKey);
            if (!File.Exists(path))
            {
                return 0;
            }

            var root = ConfigNode.Load(path);
            if (root == null)
            {
                return 0;
            }

            var nodes = root.GetNodes("MODEL");
            service.RemoveAllModels();

            var loaded = 0;
            for (var i = 0; i < nodes.Length; i++)
            {
                var node = nodes[i];
                var sourcePath = GetValue(node, "sourcePath", string.Empty);
                if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
                {
                    DebugLog.WriteWarning("Skipped saved reference model; file missing: " + sourcePath);
                    continue;
                }

                try
                {
                    service.AddModel(
                        sourcePath,
                        model => ApplyConfigNode(model, node));
                    loaded++;
                }
                catch (Exception ex)
                {
                    DebugLog.WriteWarning("Could not restore reference model: " + sourcePath + ". " + ex.Message);
                }
            }

            DebugLog.Write("Loaded reference models for vessel=" + vesselKey + " count=" + loaded);
            return loaded;
        }

        private static ConfigNode ToConfigNode(ReferenceModel model)
        {
            var node = new ConfigNode("MODEL");
            node.AddValue("sourcePath", model.SourcePath);
            node.AddValue("opacity", ToString(model.Opacity));
            node.AddValue("renderTextures", model.RenderTextures.ToString());
            node.AddValue("pivotMode", "centered");
            node.AddValue("displayMode", model.DisplayMode.ToString());
            node.AddValue("tintColor", ToString(model.TintColor));
            node.AddValue("position", ToString(model.Transform.Position));
            node.AddValue("rotation", ToString(model.Transform.RotationEuler));
            node.AddValue("scale", ToString(model.Transform.Scale));
            node.AddValue("sliceMode", model.SliceMode.ToString());
            node.AddValue("sliceSide", model.SliceSide.ToString());
            node.AddValue("slicePlane1Position", ToString(model.SlicePlane1Position));
            node.AddValue("slicePlane1Rotation", ToString(model.SlicePlane1RotationEuler));
            node.AddValue("slicePlane2Position", ToString(model.SlicePlane2Position));
            node.AddValue("slicePlane2Rotation", ToString(model.SlicePlane2RotationEuler));
            node.AddValue("sliceOutlineColor", ToString(model.SliceOutlineColor));
            node.AddValue("sliceOutlineWorldWidth", ToString(model.SliceOutlineWidth));
            return node;
        }

        private static void ApplyConfigNode(ReferenceModel model, ConfigNode node)
        {
            model.SetOpacity(GetFloat(node, "opacity", model.Opacity));
            model.SetTextureRendering(GetBool(node, "renderTextures", model.RenderTextures));
            var rotation = GetFloat3(node, "rotation", model.Transform.RotationEuler);
            if (model.Format == ReferenceModelFormat.Stl && Math.Abs(rotation.X + 90f) < 0.001f)
            {
                // Prior releases stored the STL import conversion in rotation.X.
                // The conversion is now baked into mesh vertices, so retain only the
                // user's own X rotation while preserving the saved Y and Z values.
                rotation = new Float3(0f, rotation.Y, rotation.Z);
            }
            var scale = GetFloat3(node, "scale", model.Transform.Scale);
            var position = GetFloat3(node, "position", model.Transform.Position);
            if (!string.Equals(GetValue(node, "pivotMode", string.Empty), "centered", StringComparison.OrdinalIgnoreCase))
            {
                position = AddLegacyPivotOffset(position, rotation, scale, model.PivotOffset);
            }

            model.Transform.SetRotation(rotation);
            model.Transform.SetScale(scale);
            model.Transform.SetPosition(position);
            model.SetDisplayMode(GetEnum(node, "displayMode", model.DisplayMode));
            model.SetTintColor(GetFloat4(node, "tintColor", model.TintColor));
            model.SetSliceMode(GetEnum(node, "sliceMode", model.SliceMode));
            model.SetSliceSide(GetEnum(node, "sliceSide", model.SliceSide));
            model.SetSlicePlane1(
                GetFloat3(node, "slicePlane1Position", model.SlicePlane1Position),
                GetFloat3(node, "slicePlane1Rotation", model.SlicePlane1RotationEuler));
            model.SetSlicePlane2(
                GetFloat3(node, "slicePlane2Position", model.SlicePlane2Position),
                GetFloat3(node, "slicePlane2Rotation", model.SlicePlane2RotationEuler));
            model.SetSliceOutlineColor(GetFloat4(node, "sliceOutlineColor", model.SliceOutlineColor));
            var savedWorldWidth = GetValue(node, "sliceOutlineWorldWidth", string.Empty);
            if (!string.IsNullOrWhiteSpace(savedWorldWidth))
            {
                model.SetSliceOutlineWidth(GetFloat(node, "sliceOutlineWorldWidth", model.SliceOutlineWidth));
            }
            else
            {
                // Before absolute-width outlines, the stored value was expressed in
                // model-local units and inherited the model transform scale.
                var legacyLocalWidth = GetFloat(node, "sliceOutlineWidth", 1f);
                var averageScale = (Math.Abs(scale.X) + Math.Abs(scale.Y) + Math.Abs(scale.Z)) / 3f;
                model.SetSliceOutlineWidth(legacyLocalWidth * Math.Max(averageScale, 0.000001f));
            }
        }

        private static Float3 AddLegacyPivotOffset(Float3 position, Float3 rotationEuler, Float3 scale, Float3 pivotOffset)
        {
            if (Math.Abs(pivotOffset.X) < 1e-6f && Math.Abs(pivotOffset.Y) < 1e-6f && Math.Abs(pivotOffset.Z) < 1e-6f)
            {
                return position;
            }

            var local = new Float3(pivotOffset.X * scale.X, pivotOffset.Y * scale.Y, pivotOffset.Z * scale.Z);
            var rotated = Quaternion.Euler(rotationEuler.X, rotationEuler.Y, rotationEuler.Z) * new Vector3(local.X, local.Y, local.Z);
            return new Float3(position.X + rotated.x, position.Y + rotated.y, position.Z + rotated.z);
        }

        private static string ToString(float value)
        {
            return value.ToString("R", CultureInfo.InvariantCulture);
        }

        private static string ToString(Float3 value)
        {
            return ToString(value.X) + "," + ToString(value.Y) + "," + ToString(value.Z);
        }

        private static string ToString(Float4 value)
        {
            return ToString(value.X) + "," + ToString(value.Y) + "," + ToString(value.Z) + "," + ToString(value.W);
        }

        private static string GetValue(ConfigNode node, string name, string fallback)
        {
            if (node == null || !node.HasValue(name))
            {
                return fallback;
            }

            var value = node.GetValue(name);
            return string.IsNullOrWhiteSpace(value) ? fallback : value;
        }

        private static float GetFloat(ConfigNode node, string name, float fallback)
        {
            float value;
            return float.TryParse(GetValue(node, name, string.Empty), NumberStyles.Float, CultureInfo.InvariantCulture, out value) ? value : fallback;
        }

        private static bool GetBool(ConfigNode node, string name, bool fallback)
        {
            bool value;
            return bool.TryParse(GetValue(node, name, string.Empty), out value) ? value : fallback;
        }

        private static Float3 GetFloat3(ConfigNode node, string name, Float3 fallback)
        {
            var parts = GetValue(node, name, string.Empty).Split(',');
            if (parts.Length != 3)
            {
                return fallback;
            }

            float x;
            float y;
            float z;
            if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) ||
                !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) ||
                !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z))
            {
                return fallback;
            }

            return new Float3(x, y, z);
        }

        private static Float4 GetFloat4(ConfigNode node, string name, Float4 fallback)
        {
            var parts = GetValue(node, name, string.Empty).Split(',');
            if (parts.Length != 4)
            {
                return fallback;
            }

            float x;
            float y;
            float z;
            float w;
            if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) ||
                !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) ||
                !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z) ||
                !float.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out w))
            {
                return fallback;
            }

            return new Float4(x, y, z, w);
        }

        private static T GetEnum<T>(ConfigNode node, string name, T fallback) where T : struct
        {
            T value;
            return Enum.TryParse(GetValue(node, name, string.Empty), true, out value) ? value : fallback;
        }
    }

    public static class DebugLog
    {
        public static void Write(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            Debug.Log("[Stencil] " + message);
        }

        public static void WriteWarning(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            Debug.LogWarning("[Stencil] " + message);
        }

        public static void WriteError(string message)
        {
            if (string.IsNullOrWhiteSpace(message))
            {
                return;
            }

            Debug.LogError("[Stencil] " + message);
        }
    }

    public sealed class StencilIconProvider
    {
        private readonly Type _texture2DType;
        private object _cachedToolbarIcon;

        public StencilIconProvider()
        {
            _texture2DType = Type.GetType("UnityEngine.Texture2D, UnityEngine");
        }

        public bool IsRuntimeAvailable
        {
            get { return _texture2DType != null; }
        }

        public bool TryGetToolbarIcon(out object texture)
        {
            texture = null;
            if (!IsRuntimeAvailable)
            {
                return false;
            }

            if (_cachedToolbarIcon != null)
            {
                texture = _cachedToolbarIcon;
                return true;
            }

            var paths = ModAssets.GetToolbarIconCandidatePaths();
            for (var i = 0; i < paths.Length; i++)
            {
                var path = paths[i];
                if (!File.Exists(path))
                {
                    continue;
                }

                var bytes = File.ReadAllBytes(path);
                if (bytes == null || bytes.Length == 0)
                {
                    continue;
                }

                var tex = Activator.CreateInstance(_texture2DType, new object[] { 2, 2 });
                var loadImage = _texture2DType.GetMethod("LoadImage", new[] { typeof(byte[]) });
                if (loadImage == null)
                {
                    continue;
                }

                var loaded = loadImage.Invoke(tex, new object[] { bytes });
                if (loaded is bool && !((bool)loaded))
                {
                    continue;
                }

                _cachedToolbarIcon = tex;
                texture = tex;
                return true;
            }

            var dbTexture = TryLoadFromGameDatabase();
            if (dbTexture != null)
            {
                _cachedToolbarIcon = dbTexture;
                texture = dbTexture;
                return true;
            }

            return false;
        }

        private static Texture2D TryLoadFromGameDatabase()
        {
            try
            {
                if (GameDatabase.Instance == null)
                {
                    return null;
                }

                var texture = GameDatabase.Instance.GetTexture("Stencil/Resources/StencilToolbar", false);
                if (texture != null)
                {
                    return texture;
                }

                texture = GameDatabase.Instance.GetTexture("Stencil/Resources/Stencil2", false);
                if (texture != null)
                {
                    return texture;
                }

                var textureInfo = GameDatabase.Instance.GetTextureInfo("Stencil/Resources/StencilToolbar");
                if (textureInfo != null)
                {
                    return textureInfo.texture;
                }

                textureInfo = GameDatabase.Instance.GetTextureInfo("Stencil/Resources/Stencil2");
                if (textureInfo != null)
                {
                    return textureInfo.texture;
                }

                return null;
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Could not load toolbar icon from GameDatabase. " + ex.Message);
                return null;
            }
        }
    }

    public sealed class EditorWindowState
    {
        public bool IsVisible { get; private set; }
        public Guid? SelectedModelId { get; private set; }
        public string PendingImportPath { get; set; }
        public FloatRect WindowRect { get; private set; }
        public string LastStatusMessage { get; private set; }

        public EditorWindowState()
        {
            WindowRect = new FloatRect(240f, 120f, 460f, 420f);
            LastStatusMessage = "Ready";
        }

        public void Show()
        {
            IsVisible = true;
        }

        public void Hide()
        {
            IsVisible = false;
        }

        public void Toggle()
        {
            IsVisible = !IsVisible;
        }

        public void SelectModel(Guid? modelId)
        {
            SelectedModelId = modelId;
        }

        public void SetWindowRect(FloatRect rect)
        {
            WindowRect = rect;
        }

        public void SetStatus(string message)
        {
            LastStatusMessage = string.IsNullOrWhiteSpace(message) ? "Ready" : message;
        }
    }

    public sealed class EditorModelListItem
    {
        public Guid Id { get; private set; }
        public string Name { get; private set; }
        public string Format { get; private set; }
        public bool IsSelected { get; private set; }

        public EditorModelListItem(Guid id, string name, string format, bool isSelected)
        {
            Id = id;
            Name = name;
            Format = format;
            IsSelected = isSelected;
        }
    }

    public sealed class EditorWindowSnapshot
    {
        public bool IsVisible { get; private set; }
        public FloatRect WindowRect { get; private set; }
        public string PendingImportPath { get; private set; }
        public string LastStatusMessage { get; private set; }
        public EditorModelListItem[] Models { get; private set; }

        public EditorWindowSnapshot(
            bool isVisible,
            FloatRect windowRect,
            string pendingImportPath,
            string lastStatusMessage,
            EditorModelListItem[] models)
        {
            IsVisible = isVisible;
            WindowRect = windowRect;
            PendingImportPath = pendingImportPath;
            LastStatusMessage = lastStatusMessage;
            Models = models ?? new EditorModelListItem[0];
        }
    }

    public sealed class EditorWindowController
    {
        private readonly EditorReferenceModelService _service;
        private readonly EditorWindowState _state;

        public EditorWindowController(EditorReferenceModelService service, EditorWindowState state)
        {
            if (service == null)
            {
                throw new ArgumentNullException("service");
            }

            if (state == null)
            {
                throw new ArgumentNullException("state");
            }

            _service = service;
            _state = state;
        }

        public EditorWindowState State
        {
            get { return _state; }
        }

        public IReadOnlyList<ReferenceModel> Models
        {
            get { return _service.Models; }
        }

        public Guid ImportFromPendingPath()
        {
            var model = _service.AddModel(_state.PendingImportPath);
            _state.SelectModel(model.Id);
            _state.SetStatus("Imported: " + Path.GetFileName(model.SourcePath));
            return model.Id;
        }

        public bool TryImportFromPendingPath(out Guid importedModelId, out string error)
        {
            importedModelId = Guid.Empty;
            error = null;

            try
            {
                importedModelId = ImportFromPendingPath();
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                _state.SetStatus("Import failed: " + ex.Message);
                DebugLog.WriteError("ImportFromPendingPath failed. " + ex);
                return false;
            }
        }

        public bool RemoveSelected()
        {
            if (!_state.SelectedModelId.HasValue)
            {
                return false;
            }

            var removed = _service.RemoveModel(_state.SelectedModelId.Value);
            if (removed)
            {
                _state.SelectModel(null);
                _state.SetStatus("Selected model removed.");
            }

            return removed;
        }

        public int RemoveAll()
        {
            var removedCount = _service.RemoveAllModels();
            _state.SelectModel(null);
            _state.SetStatus("Removed models: " + removedCount.ToString(CultureInfo.InvariantCulture));
            return removedCount;
        }

        public bool SelectByIndex(int index)
        {
            if (index < 0 || index >= _service.Models.Count)
            {
                return false;
            }

            _state.SelectModel(_service.Models[index].Id);
            return true;
        }

        public bool SelectNextModel()
        {
            if (_service.Models.Count == 0)
            {
                _state.SelectModel(null);
                return false;
            }

            if (!_state.SelectedModelId.HasValue)
            {
                _state.SelectModel(_service.Models[0].Id);
                return true;
            }

            var currentIndex = FindSelectedIndex();
            if (currentIndex < 0)
            {
                _state.SelectModel(_service.Models[0].Id);
                return true;
            }

            var nextIndex = (currentIndex + 1) % _service.Models.Count;
            _state.SelectModel(_service.Models[nextIndex].Id);
            return true;
        }

        public bool SelectPreviousModel()
        {
            if (_service.Models.Count == 0)
            {
                _state.SelectModel(null);
                return false;
            }

            if (!_state.SelectedModelId.HasValue)
            {
                _state.SelectModel(_service.Models[_service.Models.Count - 1].Id);
                return true;
            }

            var currentIndex = FindSelectedIndex();
            if (currentIndex < 0)
            {
                _state.SelectModel(_service.Models[_service.Models.Count - 1].Id);
                return true;
            }

            var prevIndex = (currentIndex - 1 + _service.Models.Count) % _service.Models.Count;
            _state.SelectModel(_service.Models[prevIndex].Id);
            return true;
        }

        public ReferenceModel GetSelectedModelOrNull()
        {
            if (!_state.SelectedModelId.HasValue)
            {
                return null;
            }

            for (var i = 0; i < _service.Models.Count; i++)
            {
                if (_service.Models[i].Id == _state.SelectedModelId.Value)
                {
                    return _service.Models[i];
                }
            }

            return null;
        }

        public EditorWindowSnapshot GetSnapshot()
        {
            var items = new EditorModelListItem[_service.Models.Count];
            for (var i = 0; i < _service.Models.Count; i++)
            {
                var model = _service.Models[i];
                var selected = _state.SelectedModelId.HasValue && _state.SelectedModelId.Value == model.Id;
                items[i] = new EditorModelListItem(
                    model.Id,
                    Path.GetFileName(model.SourcePath),
                    model.Format.ToString(),
                    selected);
            }

            return new EditorWindowSnapshot(
                _state.IsVisible,
                _state.WindowRect,
                _state.PendingImportPath,
                _state.LastStatusMessage,
                items);
        }

        public void SetSelectedOpacity(float opacity)
        {
            var id = GetSelectedId();
            _service.SetOpacity(id, opacity);
            _state.SetStatus("Opacity set to " + opacity.ToString("0.00", CultureInfo.InvariantCulture));
        }

        public void SetSelectedTextureRendering(bool enabled)
        {
            var id = GetSelectedId();
            _service.SetTextureRendering(id, enabled);
            _state.SetStatus(enabled ? "Texture display enabled." : "Texture display disabled.");
        }

        public void SetSelectedDisplayMode(ReferenceDisplayMode mode)
        {
            var id = GetSelectedId();
            _service.SetDisplayMode(id, mode);
            _state.SetStatus("Display mode: " + mode);
        }

        public void SetSelectedTintColor(Float4 color)
        {
            var id = GetSelectedId();
            _service.SetTintColor(id, color);
            _state.SetStatus("Tint color updated.");
        }

        public void SetSelectedSliceMode(ReferenceSliceMode mode)
        {
            var id = GetSelectedId();
            _service.SetSliceMode(id, mode);
            _state.SetStatus("Slice mode: " + mode);
        }

        public void SetSelectedSliceSide(ReferenceSliceSide side)
        {
            var id = GetSelectedId();
            _service.SetSliceSide(id, side);
            _state.SetStatus("Slice side: " + side);
        }

        public void SetSelectedSlicePlane1(Float3 position, Float3 rotationEuler)
        {
            var id = GetSelectedId();
            _service.SetSlicePlane1(id, position, rotationEuler);
            _state.SetStatus("Slice plane A updated.");
        }

        public void SetSelectedSlicePlane2(Float3 position, Float3 rotationEuler)
        {
            var id = GetSelectedId();
            _service.SetSlicePlane2(id, position, rotationEuler);
            _state.SetStatus("Slice plane B updated.");
        }

        public void SetSelectedSliceOutlineColor(Float4 color)
        {
            var id = GetSelectedId();
            _service.SetSliceOutlineColor(id, color);
            _state.SetStatus("Slice outline color updated.");
        }

        public void SetSelectedSliceOutlineWidth(float width)
        {
            var id = GetSelectedId();
            _service.SetSliceOutlineWidth(id, width);
            _state.SetStatus("Slice outline width updated.");
        }

        public void SetSelectedUniformScale(float scale)
        {
            if (scale <= 0f)
            {
                throw new ArgumentOutOfRangeException("scale", "Scale must be > 0.");
            }

            ScaleSelected(new Float3(scale, scale, scale));
            _state.SetStatus("Uniform scale set to " + scale.ToString("0.######", CultureInfo.InvariantCulture));
        }

        public void MoveSelected(Float3 position)
        {
            var id = GetSelectedId();
            _service.Move(id, position);
            _state.SetStatus("Position updated.");
        }

        public void RotateSelected(Float3 rotationEuler)
        {
            var id = GetSelectedId();
            _service.Rotate(id, rotationEuler);
            _state.SetStatus("Rotation updated.");
        }

        public void ScaleSelected(Float3 scale)
        {
            var id = GetSelectedId();
            _service.Scale(id, scale);
            _state.SetStatus("Scale updated.");
        }

        private Guid GetSelectedId()
        {
            if (!_state.SelectedModelId.HasValue)
            {
                throw new InvalidOperationException("No reference model selected.");
            }

            return _state.SelectedModelId.Value;
        }

        private int FindSelectedIndex()
        {
            if (!_state.SelectedModelId.HasValue)
            {
                return -1;
            }

            for (var i = 0; i < _service.Models.Count; i++)
            {
                if (_service.Models[i].Id == _state.SelectedModelId.Value)
                {
                    return i;
                }
            }

            return -1;
        }
    }

    public sealed class KspReferenceModelRuntime : IDisposable
    {
        private const float RotationGizmoRadiusScale = 0.50f;
        private const float SliceRotationGizmoRadiusScale = 0.50f;
        private readonly EditorReferenceModelService _service;
        private readonly UnityReflectionFacade _unity;
        private readonly Dictionary<Guid, object> _visuals;
        private readonly Dictionary<Guid, int> _visualSignatures;
        private bool _windingFlipped;
        private Guid? _selectedModelId;
        private int _activeGizmoAxis = -1;
        private int _hoveredGizmoAxis = -1;
        private int _gizmoMode;
        private float _dragStartAxisParameter;
        private float _dragStartAngle;
        private Float3 _dragStartPosition;
        private Float3 _dragStartRotation;
        private Quaternion _dragStartQuaternion;
        private Quaternion _sliceDragStartWorldRotation;
        private Vector3 _sliceDragStartWorldNormal;
        private Vector3 _dragStartGizmoCenter;
        private bool _gizmoVisible = true;
        private bool _pointerBlockedByUi;
        private bool _consumeEditorClick;
        private bool _gizmoCenterHovered;
        private bool _sliceGizmoActive;
        private bool _slicePlaneA = true;
        private bool _slicePreviewActive;
        private Float3 _slicePreviewPosition;
        private Float3 _slicePreviewRotation;
        private float _modelBrightness = 1f;

        public KspReferenceModelRuntime(EditorReferenceModelService service)
        {
            if (service == null)
            {
                throw new ArgumentNullException("service");
            }

            _service = service;
            _unity = new UnityReflectionFacade();
            _visuals = new Dictionary<Guid, object>();
            _visualSignatures = new Dictionary<Guid, int>();

            _service.ModelAdded += OnModelAdded;
            _service.ModelUpdated += OnModelUpdated;
            _service.ModelRemoved += OnModelRemoved;
        }

        public bool IsRuntimeAvailable
        {
            get { return _unity.IsAvailable; }
        }

        public void Start()
        {
            for (var i = 0; i < _service.Models.Count; i++)
            {
                OnModelAdded(_service.Models[i]);
            }
        }

        public void Tick()
        {
            if (!_unity.IsAvailable)
            {
                return;
            }

            _unity.ProcessDeferredNormals(1, 4);
            if (!_gizmoVisible)
            {
                _activeGizmoAxis = -1;
                _hoveredGizmoAxis = -1;
                _unity.HideSelectionGizmo();
                return;
            }

            UpdateGizmoInput();
            UpdateSelectionGizmo();
        }

        public bool IsGizmoVisible
        {
            get { return _gizmoVisible; }
        }

        public bool ShouldLockEditorInput
        {
            get { return _pointerBlockedByUi || _consumeEditorClick || (_gizmoVisible && (_gizmoCenterHovered || _activeGizmoAxis >= 0 || _hoveredGizmoAxis >= 0)); }
        }

        public void SetPointerBlockedByUi(bool blocked)
        {
            _pointerBlockedByUi = blocked;
        }

        public void SetSliceGizmo(bool active, bool planeA)
        {
            if (_sliceGizmoActive != active || _slicePlaneA != planeA)
            {
                _activeGizmoAxis = -1;
                _hoveredGizmoAxis = -1;
                _slicePreviewActive = false;
                _unity.InvalidateSelectionGizmoGeometry();
            }
            _sliceGizmoActive = active;
            _slicePlaneA = planeA;
        }

        public void SetGizmoVisible(bool visible)
        {
            if (_gizmoVisible == visible)
            {
                return;
            }

            _gizmoVisible = visible;
            if (!_gizmoVisible)
            {
                _activeGizmoAxis = -1;
                _hoveredGizmoAxis = -1;
                _unity.HideSelectionGizmo();
            }
        }

        public void SetModelBrightness(float brightness)
        {
            brightness = Mathf.Clamp(brightness, 0.25f, 3f);
            if (Math.Abs(_modelBrightness - brightness) < 0.001f)
            {
                return;
            }

            _modelBrightness = brightness;
            _unity.SetModelBrightness(brightness);
            for (var i = 0; i < _service.Models.Count; i++)
            {
                var model = _service.Models[i];
                object gameObject;
                if (model != null && _visuals.TryGetValue(model.Id, out gameObject))
                {
                    _unity.ApplyVisualMode(gameObject, model, _windingFlipped);
                }
            }
        }

        public void SetSelectedModel(Guid? modelId)
        {
            _selectedModelId = modelId;
        }

        public bool WindingFlipped
        {
            get { return _windingFlipped; }
        }

        public void SetWindingFlipped(bool flipped)
        {
            if (_windingFlipped == flipped)
            {
                return;
            }

            _windingFlipped = flipped;
            if (!_unity.IsAvailable)
            {
                return;
            }

            // Flipping winding on all existing visuals
            // (each call swaps indices, so toggling twice restores original)
            foreach (var kvp in _visuals)
            {
                _unity.FlipMeshWinding(kvp.Value);
            }
        }

        public void Dispose()
        {
            _service.ModelAdded -= OnModelAdded;
            _service.ModelUpdated -= OnModelUpdated;
            _service.ModelRemoved -= OnModelRemoved;

            var ids = new List<Guid>(_visuals.Keys);
            for (var i = 0; i < ids.Count; i++)
            {
                RemoveVisual(ids[i]);
            }

            _unity.HideSelectionGizmo();
            _unity.ClearDeferredNormalMeshes();
            _unity.ClearTextureCache();
        }

        private void OnModelAdded(ReferenceModel model)
        {
            if (!_unity.IsAvailable || model == null || !model.Mesh.HasGeometry)
            {
                return;
            }

            try
            {
                var addWatch = System.Diagnostics.Stopwatch.StartNew();
                var go = _unity.CreateReferenceObject("Stencil-Reference-" + model.Id, model);
                _visuals[model.Id] = go;
                _unity.ApplyTransform(go, model.Transform);
                _unity.ApplyVisualMode(go, model, _windingFlipped);
                _visualSignatures[model.Id] = GetVisualSignature(model);
                if (_windingFlipped)
                {
                    _unity.FlipMeshWinding(go);
                }
                addWatch.Stop();

                var vertexCount = model.Mesh != null && model.Mesh.Vertices != null ? model.Mesh.Vertices.Length : 0;
                var triangleCount = model.Mesh != null && model.Mesh.Triangles != null ? model.Mesh.Triangles.Length / 3 : 0;
                DebugLog.Write(
                    "Runtime add model=" + model.Id +
                    " v=" + vertexCount +
                    " t=" + triangleCount +
                    " totalMs=" + addWatch.ElapsedMilliseconds);
            }
            catch (Exception ex)
            {
                DebugLog.WriteError("Failed to create runtime visual for model " + model.Id + ". " + ex);
            }
        }

        private void OnModelUpdated(ReferenceModel model)
        {
            if (!_unity.IsAvailable || model == null)
            {
                return;
            }

            object go;
            if (!_visuals.TryGetValue(model.Id, out go))
            {
                OnModelAdded(model);
                return;
            }

            try
            {
                _unity.ApplyTransform(go, model.Transform);
                var visualSignature = GetVisualSignature(model);
                int previousVisualSignature;
                if (!_visualSignatures.TryGetValue(model.Id, out previousVisualSignature) || previousVisualSignature != visualSignature)
                {
                    _unity.ApplyVisualMode(go, model, _windingFlipped);
                    _visualSignatures[model.Id] = visualSignature;
                }
            }
            catch (Exception ex)
            {
                DebugLog.WriteError("Failed to update runtime visual for model " + model.Id + ". " + ex);
            }
        }

        private void OnModelRemoved(Guid id)
        {
            RemoveVisual(id);
        }

        private void RemoveVisual(Guid id)
        {
            object go;
            if (!_visuals.TryGetValue(id, out go))
            {
                return;
            }

            _unity.ForgetSliceCache(id);
            if (_selectedModelId.HasValue && _selectedModelId.Value == id)
            {
                _selectedModelId = null;
                _unity.HideSelectionGizmo();
            }
            _unity.Destroy(go);
            _visuals.Remove(id);
            _visualSignatures.Remove(id);
        }

        private static int GetVisualSignature(ReferenceModel model)
        {
            unchecked
            {
                var hash = 17;
                hash = (hash * 31) + model.DisplayMode.GetHashCode();
                hash = (hash * 31) + model.Opacity.GetHashCode();
                hash = (hash * 31) + model.RenderTextures.GetHashCode();
                hash = (hash * 31) + model.TintColor.X.GetHashCode();
                hash = (hash * 31) + model.TintColor.Y.GetHashCode();
                hash = (hash * 31) + model.TintColor.Z.GetHashCode();
                hash = (hash * 31) + model.TintColor.W.GetHashCode();
                // Absolute-width slice outlines must rebuild their local geometry
                // whenever the parent model scale changes.
                hash = (hash * 31) + model.Transform.Scale.X.GetHashCode();
                hash = (hash * 31) + model.Transform.Scale.Y.GetHashCode();
                hash = (hash * 31) + model.Transform.Scale.Z.GetHashCode();
                hash = (hash * 31) + model.SliceMode.GetHashCode();
                hash = (hash * 31) + model.SliceSide.GetHashCode();
                hash = (hash * 31) + model.SlicePlane1Position.X.GetHashCode();
                hash = (hash * 31) + model.SlicePlane1Position.Y.GetHashCode();
                hash = (hash * 31) + model.SlicePlane1Position.Z.GetHashCode();
                hash = (hash * 31) + model.SlicePlane1RotationEuler.X.GetHashCode();
                hash = (hash * 31) + model.SlicePlane1RotationEuler.Y.GetHashCode();
                hash = (hash * 31) + model.SlicePlane1RotationEuler.Z.GetHashCode();
                hash = (hash * 31) + model.SlicePlane2Position.X.GetHashCode();
                hash = (hash * 31) + model.SlicePlane2Position.Y.GetHashCode();
                hash = (hash * 31) + model.SlicePlane2Position.Z.GetHashCode();
                hash = (hash * 31) + model.SlicePlane2RotationEuler.X.GetHashCode();
                hash = (hash * 31) + model.SlicePlane2RotationEuler.Y.GetHashCode();
                hash = (hash * 31) + model.SlicePlane2RotationEuler.Z.GetHashCode();
                hash = (hash * 31) + model.SliceOutlineColor.X.GetHashCode();
                hash = (hash * 31) + model.SliceOutlineColor.Y.GetHashCode();
                hash = (hash * 31) + model.SliceOutlineColor.Z.GetHashCode();
                hash = (hash * 31) + model.SliceOutlineColor.W.GetHashCode();
                hash = (hash * 31) + model.SliceOutlineWidth.GetHashCode();
                return hash;
            }
        }

        private void UpdateSelectionGizmo()
        {
            if (!_selectedModelId.HasValue)
            {
                _activeGizmoAxis = -1;
                _hoveredGizmoAxis = -1;
                _unity.HideSelectionGizmo();
                return;
            }

            ReferenceModel selected = null;
            for (var i = 0; i < _service.Models.Count; i++)
            {
                if (_service.Models[i].Id == _selectedModelId.Value)
                {
                    selected = _service.Models[i];
                    break;
                }
            }

            if (selected == null)
            {
                _unity.HideSelectionGizmo();
                return;
            }

            object go;
            if (!_visuals.TryGetValue(selected.Id, out go))
            {
                _activeGizmoAxis = -1;
                _hoveredGizmoAxis = -1;
                _unity.HideSelectionGizmo();
                return;
            }

            if (_sliceGizmoActive && selected.SliceMode != ReferenceSliceMode.All)
            {
                _unity.ApplySliceGizmo(selected, _slicePlaneA, CalculateGizmoLength(selected), _activeGizmoAxis, _hoveredGizmoAxis,
                    _slicePreviewActive ? _slicePreviewPosition : (_slicePlaneA ? selected.SlicePlane1Position : selected.SlicePlane2Position),
                    _slicePreviewActive ? _slicePreviewRotation : (_slicePlaneA ? selected.SlicePlane1RotationEuler : selected.SlicePlane2RotationEuler),
                    _slicePreviewActive);
            }
            else
            {
                _unity.ApplySelectionGizmo(go, selected, CalculateGizmoLength(selected), _activeGizmoAxis, _hoveredGizmoAxis, _gizmoMode);
            }
        }

        private void UpdateGizmoInput()
        {
            if (_consumeEditorClick)
            {
                if (!UnityEngine.Input.GetMouseButton(0))
                {
                    _consumeEditorClick = false;
                }
                return;
            }

            if (_pointerBlockedByUi && _activeGizmoAxis < 0)
            {
                _hoveredGizmoAxis = -1;
                return;
            }

            var selected = GetSelectedModelOrNull();
            if (selected == null)
            {
                _activeGizmoAxis = -1;
                _hoveredGizmoAxis = -1;
                return;
            }

            var camera = Camera.main;
            if (camera == null)
            {
                _hoveredGizmoAxis = -1;
                return;
            }

            var ray = camera.ScreenPointToRay(UnityEngine.Input.mousePosition);
            var center = ToVector3(CalculateModelWorldCenter(selected));
            var axisLength = CalculateGizmoLength(selected);
            // Keep picking aligned with the visible meshes.  These dimensions intentionally
            // match ApplySelectionGizmo rather than the wider visual-tuning values used before.
            var axisWidth = Mathf.Clamp(axisLength * 0.025f, 0.025f, 0.12f);
            var centerRadius = axisWidth * 1.35f;
            var axisStart = centerRadius * 0.35f;
            var arrowLength = Mathf.Max(axisLength * 0.62f, centerRadius * 2.8f);
            var rotationRadius = axisLength * RotationGizmoRadiusScale;
            var modelRotation = Quaternion.Euler(
                selected.Transform.RotationEuler.X,
                selected.Transform.RotationEuler.Y,
                selected.Transform.RotationEuler.Z);

            if (_sliceGizmoActive && selected.SliceMode != ReferenceSliceMode.All)
            {
                UpdateSliceGizmoInput(selected, ray, modelRotation, axisLength, axisWidth);
                return;
            }

            if (_activeGizmoAxis < 0)
            {
                _hoveredGizmoAxis = _gizmoMode == 0
                    ? HitTestGizmoAxis(ray, center, axisStart, arrowLength, axisWidth)
                    : HitTestRotationAxis(ray, center, rotationRadius, axisWidth, modelRotation);
            }

            _gizmoCenterHovered = HitTestGizmoCenter(ray, center, centerRadius * 1.6f);
            if (UnityEngine.Input.GetMouseButtonDown(0) && _gizmoCenterHovered)
            {
                _gizmoMode = _gizmoMode == 0 ? 1 : 0;
                _activeGizmoAxis = -1;
                _hoveredGizmoAxis = -1;
                _consumeEditorClick = true;
                return;
            }

            if (UnityEngine.Input.GetMouseButtonDown(0) && _hoveredGizmoAxis >= 0)
            {
                _activeGizmoAxis = _hoveredGizmoAxis;
                _dragStartGizmoCenter = center;
                if (_gizmoMode == 0)
                {
                    _dragStartAxisParameter = GetRayAxisParameter(ray, center, GetAxisVector(_activeGizmoAxis));
                    _dragStartPosition = selected.Transform.Position;
                }
                else
                {
                    _dragStartAngle = GetRayRotationAngle(ray, center, _activeGizmoAxis, modelRotation);
                    _dragStartRotation = selected.Transform.RotationEuler;
                    _dragStartQuaternion = modelRotation;
                }
            }

            if (_activeGizmoAxis >= 0 && UnityEngine.Input.GetMouseButton(0))
            {
                if (_gizmoMode == 0)
                {
                    var axis = GetAxisVector(_activeGizmoAxis);
                    var axisParameter = GetRayAxisParameter(ray, _dragStartGizmoCenter, axis);
                    var delta = axis * (axisParameter - _dragStartAxisParameter);
                    _service.Move(selected.Id, new Float3(
                        _dragStartPosition.X + delta.x,
                        _dragStartPosition.Y + delta.y,
                        _dragStartPosition.Z + delta.z));
                }
                else
                {
                    var angle = GetRayRotationAngle(ray, _dragStartGizmoCenter, _activeGizmoAxis, _dragStartQuaternion);
                    var deltaAngle = Mathf.DeltaAngle(_dragStartAngle, angle);
                    var localAxis = GetAxisVector(_activeGizmoAxis);
                    var result = _dragStartQuaternion * Quaternion.AngleAxis(deltaAngle, localAxis);
                    var euler = result.eulerAngles;
                    var rotation = new Float3(euler.x, euler.y, euler.z);
                    if (_activeGizmoAxis == 0) rotation = new Float3(SnapRotationAngle(rotation.X), rotation.Y, rotation.Z);
                    if (_activeGizmoAxis == 1) rotation = new Float3(rotation.X, SnapRotationAngle(rotation.Y), rotation.Z);
                    if (_activeGizmoAxis == 2) rotation = new Float3(rotation.X, rotation.Y, SnapRotationAngle(rotation.Z));
                    _service.Rotate(selected.Id, rotation);
                }
            }

            if (_activeGizmoAxis >= 0 && UnityEngine.Input.GetMouseButtonUp(0))
            {
                _activeGizmoAxis = -1;
                _hoveredGizmoAxis = _gizmoMode == 0
                    ? HitTestGizmoAxis(ray, center, axisStart, arrowLength, axisWidth)
                    : HitTestRotationAxis(ray, center, rotationRadius, axisWidth, modelRotation);
            }
        }

        private void UpdateSliceGizmoInput(ReferenceModel model, Ray ray, Quaternion modelRotation, float axisLength, float axisWidth)
        {
            var localPosition = _slicePreviewActive ? _slicePreviewPosition : (_slicePlaneA ? model.SlicePlane1Position : model.SlicePlane2Position);
            var localEuler = _slicePreviewActive ? _slicePreviewRotation : (_slicePlaneA ? model.SlicePlane1RotationEuler : model.SlicePlane2RotationEuler);
            var planeLocalRotation = Quaternion.Euler(localEuler.X, localEuler.Y, localEuler.Z);
            var worldRotation = modelRotation * planeLocalRotation;
            var scaledLocalPosition = new Vector3(
                localPosition.X * model.Transform.Scale.X,
                localPosition.Y * model.Transform.Scale.Y,
                localPosition.Z * model.Transform.Scale.Z);
            var worldCenter = ToVector3(model.Transform.Position) + modelRotation * scaledLocalPosition;
            var worldNormal = worldRotation * Vector3.right;
            var ringRadius = axisLength * SliceRotationGizmoRadiusScale;
            var normalLength = axisLength * 0.72f;

            if (_activeGizmoAxis < 0)
            {
                var normalHit = HitTestSingleGizmoAxis(ray, worldCenter, worldNormal, axisWidth * 0.5f, normalLength, axisWidth);
                _hoveredGizmoAxis = normalHit ? 3 : HitTestRotationAxis(ray, worldCenter, ringRadius, axisWidth, worldRotation);
            }

            if (UnityEngine.Input.GetMouseButtonDown(0) && _hoveredGizmoAxis >= 0)
            {
                _activeGizmoAxis = _hoveredGizmoAxis;
                _dragStartGizmoCenter = worldCenter;
                _dragStartPosition = localPosition;
                _dragStartRotation = localEuler;
                _dragStartQuaternion = planeLocalRotation;
                _sliceDragStartWorldRotation = worldRotation;
                _sliceDragStartWorldNormal = worldNormal;
                _slicePreviewPosition = localPosition;
                _slicePreviewRotation = localEuler;
                _slicePreviewActive = true;
                if (_activeGizmoAxis == 3)
                {
                    _dragStartAxisParameter = GetRayAxisParameter(ray, worldCenter, _sliceDragStartWorldNormal);
                }
                else
                {
                    _dragStartAngle = GetRayRotationAngle(ray, worldCenter, _activeGizmoAxis, _sliceDragStartWorldRotation);
                }
            }

            if (_activeGizmoAxis >= 0 && UnityEngine.Input.GetMouseButton(0))
            {
                if (_activeGizmoAxis == 3)
                {
                    var parameter = GetRayAxisParameter(ray, _dragStartGizmoCenter, _sliceDragStartWorldNormal);
                    var worldDelta = parameter - _dragStartAxisParameter;
                    var localNormal = planeLocalRotation * Vector3.right;
                    var uniformScale = Mathf.Max(0.000001f, (model.Transform.Scale.X + model.Transform.Scale.Y + model.Transform.Scale.Z) / 3f);
                    var localDelta = worldDelta / uniformScale;
                    var position = new Float3(
                        _dragStartPosition.X + localNormal.x * localDelta,
                        _dragStartPosition.Y + localNormal.y * localDelta,
                        _dragStartPosition.Z + localNormal.z * localDelta);
                    _slicePreviewPosition = position;
                    _slicePreviewRotation = _dragStartRotation;
                }
                else
                {
                    var angle = GetRayRotationAngle(ray, _dragStartGizmoCenter, _activeGizmoAxis, _sliceDragStartWorldRotation);
                    var delta = Mathf.DeltaAngle(_dragStartAngle, angle);
                    var result = _dragStartQuaternion * Quaternion.AngleAxis(delta, GetAxisVector(_activeGizmoAxis));
                    var euler = result.eulerAngles;
                    var rotation = new Float3(euler.x, euler.y, euler.z);
                    if (_activeGizmoAxis == 0) rotation = new Float3(SnapRotationAngle(rotation.X), rotation.Y, rotation.Z);
                    if (_activeGizmoAxis == 1) rotation = new Float3(rotation.X, SnapRotationAngle(rotation.Y), rotation.Z);
                    if (_activeGizmoAxis == 2) rotation = new Float3(rotation.X, rotation.Y, SnapRotationAngle(rotation.Z));
                    _slicePreviewPosition = _dragStartPosition;
                    _slicePreviewRotation = rotation;
                }
            }

            if (_activeGizmoAxis >= 0 && UnityEngine.Input.GetMouseButtonUp(0))
            {
                if (_slicePreviewActive)
                {
                    SetSlicePlane(model.Id, _slicePreviewPosition, _slicePreviewRotation);
                    _slicePreviewActive = false;
                }
                _activeGizmoAxis = -1;
            }
        }

        private void SetSlicePlane(Guid modelId, Float3 position, Float3 rotation)
        {
            if (_slicePlaneA) _service.SetSlicePlane1(modelId, position, rotation);
            else _service.SetSlicePlane2(modelId, position, rotation);
        }

        private static bool HitTestSingleGizmoAxis(Ray ray, Vector3 center, Vector3 axis, float start, float length, float width)
        {
            float rayT;
            float segmentT;
            return ClosestRaySegmentDistance(ray, center + axis * start, center + axis * length, out rayT, out segmentT) <= Mathf.Clamp(width, 0.03f, 0.14f);
        }

        private static bool HitTestGizmoCenter(Ray ray, Vector3 center, float radius)
        {
            var oc = ray.origin - center;
            var b = Vector3.Dot(oc, ray.direction.normalized);
            var c = Vector3.Dot(oc, oc) - (radius * radius);
            var discriminant = (b * b) - c;
            return discriminant >= 0f;
        }

        private static int HitTestRotationAxis(Ray ray, Vector3 center, float radius, float width, Quaternion rotation)
        {
            var threshold = Mathf.Clamp(width * 0.9f, 0.025f, 0.12f);
            var bestAxis = -1;
            var bestDistance = float.MaxValue;
            for (var axisIndex = 0; axisIndex < 3; axisIndex++)
            {
                var normal = rotation * GetAxisVector(axisIndex);
                var denom = Vector3.Dot(ray.direction, normal);
                if (Mathf.Abs(denom) < 1e-5f)
                {
                    continue;
                }

                var t = Vector3.Dot(center - ray.origin, normal) / denom;
                if (t < 0f)
                {
                    continue;
                }

                var hit = ray.origin + ray.direction * t;
                var distanceToRing = Mathf.Abs((hit - center).magnitude - radius);
                if (distanceToRing <= threshold && distanceToRing < bestDistance)
                {
                    bestDistance = distanceToRing;
                    bestAxis = axisIndex;
                }
            }

            return bestAxis;
        }

        private static float GetRayRotationAngle(Ray ray, Vector3 center, int axisIndex, Quaternion rotation)
        {
            Vector3 a;
            Vector3 b;
            Vector3 normal;
            GetRotationPlaneBasis(axisIndex, out a, out b, out normal);
            a = rotation * a;
            b = rotation * b;
            normal = rotation * normal;
            var denom = Vector3.Dot(ray.direction, normal);
            if (Mathf.Abs(denom) < 1e-5f)
            {
                return 0f;
            }

            var t = Vector3.Dot(center - ray.origin, normal) / denom;
            var hit = ray.origin + ray.direction * Mathf.Max(0f, t);
            var v = hit - center;
            return Mathf.Atan2(Vector3.Dot(v, b), Vector3.Dot(v, a)) * Mathf.Rad2Deg;
        }

        private static void GetRotationPlaneBasis(int axisIndex, out Vector3 a, out Vector3 b, out Vector3 normal)
        {
            if (axisIndex == 0)
            {
                a = Vector3.up;
                b = Vector3.forward;
                normal = Vector3.right;
                return;
            }

            if (axisIndex == 1)
            {
                a = Vector3.forward;
                b = Vector3.right;
                normal = Vector3.up;
                return;
            }

            a = Vector3.right;
            b = Vector3.up;
            normal = Vector3.forward;
        }

        private static float SnapRotationAngle(float angle)
        {
            var normalized = Mathf.Repeat(angle, 360f);
            var snapped = normalized;
            var candidates = new[] { 0f, 30f, 45f, 60f, 90f, 120f, 135f, 150f, 180f, 210f, 225f, 240f, 270f, 300f, 315f, 330f, 360f };
            var bestDelta = float.MaxValue;
            for (var i = 0; i < candidates.Length; i++)
            {
                var delta = Mathf.Abs(Mathf.DeltaAngle(normalized, candidates[i]));
                if (delta < bestDelta)
                {
                    bestDelta = delta;
                    snapped = candidates[i];
                }
            }

            return bestDelta <= 3f ? Mathf.Repeat(snapped, 360f) : angle;
        }

        private ReferenceModel GetSelectedModelOrNull()
        {
            if (!_selectedModelId.HasValue)
            {
                return null;
            }

            for (var i = 0; i < _service.Models.Count; i++)
            {
                if (_service.Models[i].Id == _selectedModelId.Value)
                {
                    return _service.Models[i];
                }
            }

            return null;
        }

        private static int HitTestGizmoAxis(Ray ray, Vector3 center, float startOffset, float axisLength, float axisWidth)
        {
            var threshold = Mathf.Clamp(axisWidth * 0.9f, 0.025f, 0.1f);
            var bestAxis = -1;
            var bestDistance = float.MaxValue;
            for (var axisIndex = 0; axisIndex < 3; axisIndex++)
            {
                var axis = GetAxisVector(axisIndex);
                var start = center + axis * startOffset;
                var end = center + axis * axisLength;
                float rayT;
                float segmentT;
                var distance = ClosestRaySegmentDistance(ray, start, end, out rayT, out segmentT);
                if (distance <= threshold && distance < bestDistance)
                {
                    bestDistance = distance;
                    bestAxis = axisIndex;
                }
            }

            return bestAxis;
        }

        private static float GetRayAxisParameter(Ray ray, Vector3 axisOrigin, Vector3 axisDirection)
        {
            var rayDirection = ray.direction.normalized;
            axisDirection = axisDirection.normalized;
            var w0 = ray.origin - axisOrigin;
            var a = Vector3.Dot(rayDirection, rayDirection);
            var b = Vector3.Dot(rayDirection, axisDirection);
            var c = Vector3.Dot(axisDirection, axisDirection);
            var d = Vector3.Dot(rayDirection, w0);
            var e = Vector3.Dot(axisDirection, w0);
            var denom = (a * c) - (b * b);
            if (Mathf.Abs(denom) < 1e-6f)
            {
                return e;
            }

            return ((a * e) - (b * d)) / denom;
        }

        private static float ClosestRaySegmentDistance(Ray ray, Vector3 segmentStart, Vector3 segmentEnd, out float rayT, out float segmentT)
        {
            var u = ray.direction.normalized;
            var v = segmentEnd - segmentStart;
            var segmentLength = v.magnitude;
            if (segmentLength < 1e-6f)
            {
                rayT = 0f;
                segmentT = 0f;
                return Vector3.Distance(ray.origin, segmentStart);
            }

            v /= segmentLength;
            var w = ray.origin - segmentStart;
            var a = Vector3.Dot(u, u);
            var b = Vector3.Dot(u, v);
            var c = Vector3.Dot(v, v);
            var d = Vector3.Dot(u, w);
            var e = Vector3.Dot(v, w);
            var denom = (a * c) - (b * b);

            if (Mathf.Abs(denom) < 1e-6f)
            {
                rayT = 0f;
                segmentT = Mathf.Clamp(e / c, 0f, segmentLength);
            }
            else
            {
                rayT = Mathf.Max(0f, ((b * e) - (c * d)) / denom);
                segmentT = Mathf.Clamp(((a * e) - (b * d)) / denom, 0f, segmentLength);
            }

            var rayPoint = ray.origin + u * rayT;
            var segmentPoint = segmentStart + v * segmentT;
            return Vector3.Distance(rayPoint, segmentPoint);
        }

        private static Vector3 GetAxisVector(int axisIndex)
        {
            if (axisIndex == 0) return Vector3.right;
            if (axisIndex == 1) return Vector3.up;
            return Vector3.forward;
        }

        private static Vector3 ToVector3(Float3 value)
        {
            return new Vector3(value.X, value.Y, value.Z);
        }

        private static float CalculateGizmoLength(ReferenceModel model)
        {
            if (model == null)
            {
                return 1.5f;
            }

            var sx = Math.Abs(model.Transform.Scale.X);
            var sy = Math.Abs(model.Transform.Scale.Y);
            var sz = Math.Abs(model.Transform.Scale.Z);
            var sizeX = Math.Abs(model.MeshBoundsSize.X) * sx;
            var sizeY = Math.Abs(model.MeshBoundsSize.Y) * sy;
            var sizeZ = Math.Abs(model.MeshBoundsSize.Z) * sz;
            var maxSize = Math.Max(sizeX, Math.Max(sizeY, sizeZ));
            return Mathf.Clamp(maxSize * 0.30f, 0.5f, 4.5f);
        }

        private static Float3 CalculateModelWorldCenter(ReferenceModel model)
        {
            if (model == null)
            {
                return model != null ? model.Transform.Position : Float3.Zero;
            }

            return model.Transform.Position;
        }
    }

    public sealed class UnityReflectionFacade
    {
        private const float RotationGizmoRadiusScale = 0.50f;
        private const float SliceRotationGizmoRadiusScale = 0.50f;
        private const float SliceEpsilon = 0.0001f;
        private const int FastPathNormalLimitVertices = 750000;
        private const int RealtimeSliceMaxTriangles = 300000;
        private const int RealtimeSliceMaxOutlineSegments = 120000;
        private const int FeatureEdgeMaxSegments = 350000;
        private const float FeatureEdgeSharpDotThreshold = 0.8660254f;
        private const float FeatureEdgeNormalSplitDotThreshold = 0.999f;
        private const double FeatureVertexQuantization = 100000.0;
        private const float SliceOutlineThinThreshold = 0.001f;

        private sealed class SliceCacheEntry
        {
            public readonly int Signature;
            public readonly ReferenceMeshData Mesh;
            public readonly Float3[] OutlineVertices;
            public readonly int[] OutlineIndices;

            public SliceCacheEntry(int signature, ReferenceMeshData mesh, Float3[] outlineVertices, int[] outlineIndices)
            {
                Signature = signature;
                Mesh = mesh;
                OutlineVertices = outlineVertices ?? new Float3[0];
                OutlineIndices = outlineIndices ?? new int[0];
            }
        }

        private sealed class SliceInputMeshCacheEntry
        {
            public readonly int SourceSignature;
            public readonly ReferenceMeshData SliceInputMesh;

            public SliceInputMeshCacheEntry(int sourceSignature, ReferenceMeshData sliceInputMesh)
            {
                SourceSignature = sourceSignature;
                SliceInputMesh = sliceInputMesh;
            }
        }

        private sealed class FeatureEdgeCacheEntry
        {
            public readonly ReferenceMeshData Source;
            public readonly Float3[] Vertices;
            public readonly int[] Indices;

            public FeatureEdgeCacheEntry(ReferenceMeshData source, Float3[] vertices, int[] indices)
            {
                Source = source;
                Vertices = vertices ?? new Float3[0];
                Indices = indices ?? new int[0];
            }
        }

        private struct FeatureVertexKey : IEquatable<FeatureVertexKey>
        {
            public readonly long X;
            public readonly long Y;
            public readonly long Z;

            public FeatureVertexKey(Float3 vertex)
            {
                X = (long)Math.Round(vertex.X * FeatureVertexQuantization);
                Y = (long)Math.Round(vertex.Y * FeatureVertexQuantization);
                Z = (long)Math.Round(vertex.Z * FeatureVertexQuantization);
            }

            public bool Equals(FeatureVertexKey other)
            {
                return X == other.X && Y == other.Y && Z == other.Z;
            }

            public override bool Equals(object value)
            {
                return value is FeatureVertexKey && Equals((FeatureVertexKey)value);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    var hash = X.GetHashCode();
                    hash = (hash * 397) ^ Y.GetHashCode();
                    hash = (hash * 397) ^ Z.GetHashCode();
                    return hash;
                }
            }
        }

        private struct FeatureEdgeKey : IEquatable<FeatureEdgeKey>
        {
            public readonly FeatureVertexKey A;
            public readonly FeatureVertexKey B;

            public FeatureEdgeKey(Float3 a, Float3 b)
            {
                var ka = new FeatureVertexKey(a);
                var kb = new FeatureVertexKey(b);
                if (CompareFeatureVertexKeys(ka, kb) <= 0)
                {
                    A = ka;
                    B = kb;
                }
                else
                {
                    A = kb;
                    B = ka;
                }
            }

            public bool Equals(FeatureEdgeKey other)
            {
                return A.Equals(other.A) && B.Equals(other.B);
            }

            public override bool Equals(object value)
            {
                return value is FeatureEdgeKey && Equals((FeatureEdgeKey)value);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    return (A.GetHashCode() * 397) ^ B.GetHashCode();
                }
            }
        }

        private sealed class FeatureEdgeInfo
        {
            public readonly Float3 A;
            public readonly Float3 B;
            public readonly Vector3 FirstNormal;
            public readonly Vector3 FirstShadingNormal;
            public int FaceCount;
            public bool IsSharp;

            public FeatureEdgeInfo(
                Float3 a,
                Float3 b,
                Vector3 normal,
                Vector3 shadingNormal)
            {
                A = a;
                B = b;
                FirstNormal = normal;
                FirstShadingNormal = shadingNormal;
                FaceCount = 1;
            }
        }

        private readonly Type _gameObjectType;
        private readonly Type _meshType;
        private readonly Type _meshFilterType;
        private readonly Type _meshRendererType;
        private readonly Type _shaderType;
        private readonly Type _materialType;
        private readonly Type _texture2DType;
        private Type _imageConversionType;
        private readonly Type _vector2Type;
        private readonly Type _vector3Type;
        private readonly Type _colorType;
        private readonly Type _unityObjectType;
        private readonly Type _indexFormatType;
        private readonly Type _meshTopologyType;

        // Cached reflection members (P0: eliminate per-frame GC pressure)
        private readonly MethodInfo _gameObjectGetComponent;
        private readonly MethodInfo _gameObjectAddComponent;
        private readonly PropertyInfo _gameObjectTransform;

        private readonly PropertyInfo _meshFilterSharedMesh;
        private readonly PropertyInfo _meshRendererMaterial;
        private readonly PropertyInfo _meshRendererMaterials;
        private readonly PropertyInfo _meshRendererSortingOrder;
        private readonly PropertyInfo _meshRendererEnabled;

        private readonly PropertyInfo _meshVertices;
        private readonly PropertyInfo _meshTriangles;
        private readonly PropertyInfo _meshUV;
        private readonly PropertyInfo _meshNormals;
        private readonly PropertyInfo _meshSubMeshCount;
        private readonly MethodInfo _meshSetTriangles;
        private readonly MethodInfo _meshRecalculateNormals;
        private readonly MethodInfo _meshRecalculateBounds;
        private readonly MethodInfo _meshClear;
        private readonly PropertyInfo _meshIndexFormat;

        private readonly MethodInfo _shaderFind;
        private readonly PropertyInfo _materialShader;
        private readonly PropertyInfo _materialColor;
        private readonly PropertyInfo _materialMainTexture;
        private readonly MethodInfo _materialSetInt;
        private readonly MethodInfo _materialSetFloat;
        private readonly MethodInfo _materialSetOverrideTag;
        private readonly MethodInfo _materialEnableKeyword;
        private readonly MethodInfo _materialDisableKeyword;
        private readonly PropertyInfo _materialRenderQueue;
        private readonly MethodInfo _textureLoadImage;
        private MethodInfo _imageConversionLoadImage;
        private bool _imageConversionResolutionAttempted;

        // Cached zero and one Vector3 instances (avoid per-frame Activator.CreateInstance)
        private object _cachedZeroVector3;
        private object _cachedOneVector3;

        private readonly Dictionary<Guid, SliceCacheEntry> _sliceCache = new Dictionary<Guid, SliceCacheEntry>();
        private readonly Dictionary<Guid, object> _sliceOutlineObjects = new Dictionary<Guid, object>();
        private readonly Dictionary<Guid, SliceInputMeshCacheEntry> _sliceInputMeshCache = new Dictionary<Guid, SliceInputMeshCacheEntry>();
        private readonly Dictionary<Guid, FeatureEdgeCacheEntry> _featureEdgeCache = new Dictionary<Guid, FeatureEdgeCacheEntry>();
        private readonly Dictionary<Guid, object> _featureEdgeObjects = new Dictionary<Guid, object>();
        private readonly Dictionary<string, object> _textureCache =
            new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _missingTexturePaths =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Queue<Mesh> _deferredNormalMeshes = new Queue<Mesh>();
        private readonly HashSet<Mesh> _deferredNormalMeshSet = new HashSet<Mesh>();
        private object _selectionGizmoRoot;
        private readonly object[] _selectionGizmoAxes = new object[3];
        private object _selectionGizmoCenter;
        private object _slicePlanePreview;
        private float _lastGizmoAxisLength = -1f;
        private int _lastGizmoActiveAxis = -2;
        private int _lastGizmoHoveredAxis = -2;
        private int _lastGizmoMode = -1;
        private float _modelBrightness = 1f;

        public UnityReflectionFacade()
        {
            _gameObjectType = ResolveUnityType("UnityEngine.GameObject");
            _meshType = ResolveUnityType("UnityEngine.Mesh");
            _meshFilterType = ResolveUnityType("UnityEngine.MeshFilter");
            _meshRendererType = ResolveUnityType("UnityEngine.MeshRenderer");
            _shaderType = ResolveUnityType("UnityEngine.Shader");
            _materialType = ResolveUnityType("UnityEngine.Material");
            _texture2DType = ResolveUnityType("UnityEngine.Texture2D");
            _vector2Type = ResolveUnityType("UnityEngine.Vector2");
            _vector3Type = ResolveUnityType("UnityEngine.Vector3");
            _colorType = ResolveUnityType("UnityEngine.Color");
            _unityObjectType = ResolveUnityType("UnityEngine.Object");
            _indexFormatType = ResolveUnityType("UnityEngine.Rendering.IndexFormat");
            _meshTopologyType = ResolveUnityType("UnityEngine.MeshTopology");

            // Cache reflection members once (P0 fix: eliminate per-frame GC pressure)
            _gameObjectGetComponent = _gameObjectType != null
                ? _gameObjectType.GetMethod("GetComponent", new[] { typeof(Type) })
                : null;
            _gameObjectAddComponent = _gameObjectType != null
                ? _gameObjectType.GetMethod("AddComponent", new[] { typeof(Type) })
                : null;
            _gameObjectTransform = _gameObjectType != null
                ? _gameObjectType.GetProperty("transform")
                : null;

            _meshFilterSharedMesh = _meshFilterType != null
                ? _meshFilterType.GetProperty("sharedMesh")
                : null;
            _meshRendererMaterial = _meshRendererType != null
                ? _meshRendererType.GetProperty("material")
                : null;
            _meshRendererMaterials = _meshRendererType != null
                ? _meshRendererType.GetProperty("materials")
                : null;
            _meshRendererSortingOrder = _meshRendererType != null
                ? _meshRendererType.GetProperty("sortingOrder")
                : null;
            _meshRendererEnabled = _meshRendererType != null
                ? _meshRendererType.GetProperty("enabled")
                : null;

            _meshVertices = _meshType != null
                ? _meshType.GetProperty("vertices")
                : null;
            _meshTriangles = _meshType != null
                ? _meshType.GetProperty("triangles")
                : null;
            _meshUV = _meshType != null
                ? _meshType.GetProperty("uv")
                : null;
            _meshNormals = _meshType != null
                ? _meshType.GetProperty("normals")
                : null;
            _meshSubMeshCount = _meshType != null
                ? _meshType.GetProperty("subMeshCount")
                : null;
            _meshSetTriangles = _meshType != null
                ? _meshType.GetMethod("SetTriangles", new[] { typeof(int[]), typeof(int) })
                : null;
            _meshRecalculateNormals = _meshType != null
                ? _meshType.GetMethod("RecalculateNormals", Type.EmptyTypes)
                : null;
            _meshRecalculateBounds = _meshType != null
                ? _meshType.GetMethod("RecalculateBounds", Type.EmptyTypes)
                : null;
            _meshClear = _meshType != null
                ? _meshType.GetMethod("Clear", Type.EmptyTypes)
                : null;
            _meshIndexFormat = _meshType != null
                ? _meshType.GetProperty("indexFormat")
                : null;

            _shaderFind = _shaderType != null
                ? _shaderType.GetMethod("Find", new[] { typeof(string) })
                : null;

            _materialShader = _materialType != null
                ? _materialType.GetProperty("shader")
                : null;
            _materialColor = _materialType != null
                ? _materialType.GetProperty("color")
                : null;
            _materialMainTexture = _materialType != null
                ? _materialType.GetProperty("mainTexture")
                : null;
            _materialSetInt = _materialType != null
                ? _materialType.GetMethod("SetInt", new[] { typeof(string), typeof(int) })
                : null;
            _materialSetFloat = _materialType != null
                ? _materialType.GetMethod("SetFloat", new[] { typeof(string), typeof(float) })
                : null;
            _materialSetOverrideTag = _materialType != null
                ? _materialType.GetMethod("SetOverrideTag", new[] { typeof(string), typeof(string) })
                : null;
            _materialEnableKeyword = _materialType != null
                ? _materialType.GetMethod("EnableKeyword", new[] { typeof(string) })
                : null;
            _materialDisableKeyword = _materialType != null
                ? _materialType.GetMethod("DisableKeyword", new[] { typeof(string) })
                : null;
            _materialRenderQueue = _materialType != null
                ? _materialType.GetProperty("renderQueue")
                : null;
            _textureLoadImage = _texture2DType != null
                ? _texture2DType.GetMethod("LoadImage", new[] { typeof(byte[]) })
                : null;
            _imageConversionType = null;
            _imageConversionLoadImage = null;
            _imageConversionResolutionAttempted = false;
        }

        private static Type ResolveUnityType(string fullName)
        {
            var assemblies = new[]
            {
                "UnityEngine.CoreModule",
                "UnityEngine.ImageConversionModule",
                "UnityEngine"
            };

            var loadedAssemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (var i = 0; i < loadedAssemblies.Length; i++)
            {
                var loadedType = loadedAssemblies[i].GetType(fullName, false);
                if (loadedType != null)
                {
                    return loadedType;
                }
            }

            for (var i = 0; i < assemblies.Length; i++)
            {
                var type = Type.GetType(fullName + ", " + assemblies[i]);
                if (type != null)
                {
                    return type;
                }

            }

            return null;
        }

        public void SetModelBrightness(float brightness)
        {
            _modelBrightness = Mathf.Clamp(brightness, 0.25f, 3f);
        }

        private void EnsureImageConversionLoader()
        {
            if (_imageConversionResolutionAttempted || _textureLoadImage != null)
            {
                return;
            }

            _imageConversionResolutionAttempted = true;
            var loadedAssemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (var i = 0; i < loadedAssemblies.Length; i++)
            {
                _imageConversionType = loadedAssemblies[i].GetType("UnityEngine.ImageConversion", false);
                if (_imageConversionType != null)
                {
                    break;
                }
            }

            _imageConversionLoadImage = FindImageConversionLoadImage(
                _imageConversionType,
                _texture2DType);
        }

        private static MethodInfo FindImageConversionLoadImage(Type imageConversionType, Type textureType)
        {
            if (imageConversionType == null || textureType == null)
            {
                return null;
            }

            var methods = imageConversionType.GetMethods(BindingFlags.Public | BindingFlags.Static);
            for (var i = 0; i < methods.Length; i++)
            {
                if (!string.Equals(methods[i].Name, "LoadImage", StringComparison.Ordinal))
                {
                    continue;
                }

                var parameters = methods[i].GetParameters();
                if (parameters.Length >= 2 &&
                    parameters[0].ParameterType.IsAssignableFrom(textureType) &&
                    parameters[1].ParameterType == typeof(byte[]))
                {
                    return methods[i];
                }
            }

            return null;
        }

        public bool IsAvailable
        {
            get
            {
                return _gameObjectType != null &&
                       _meshType != null &&
                       _meshFilterType != null &&
                       _meshRendererType != null &&
                       _shaderType != null &&
                       _materialType != null &&
                       _vector3Type != null &&
                       _colorType != null &&
                       _unityObjectType != null;
            }
        }

        // Cached Vector3 instances to avoid per-frame Activator.CreateInstance (P0 fix)
        private object GetCachedZeroVector3()
        {
            if (_cachedZeroVector3 == null && _vector3Type != null)
            {
                _cachedZeroVector3 = Activator.CreateInstance(_vector3Type, new object[] { 0f, 0f, 0f });
            }
            return _cachedZeroVector3;
        }

        private object GetCachedOneVector3()
        {
            if (_cachedOneVector3 == null && _vector3Type != null)
            {
                _cachedOneVector3 = Activator.CreateInstance(_vector3Type, new object[] { 1f, 1f, 1f });
            }
            return _cachedOneVector3;
        }

        private object CreateVector3(float x, float y, float z)
        {
            return _vector3Type != null
                ? Activator.CreateInstance(_vector3Type, new object[] { x, y, z })
                : null;
        }

        public object CreateReferenceObject(string name, ReferenceModel model)
        {
            if (!IsAvailable)
            {
                throw new InvalidOperationException("Unity runtime is not available.");
            }
            if (model == null)
            {
                throw new ArgumentNullException("model");
            }

            var gameObject = Activator.CreateInstance(_gameObjectType, new object[] { name });

            var meshFilter = _gameObjectAddComponent.Invoke(gameObject, new object[] { _meshFilterType });
            var meshRenderer = _gameObjectAddComponent.Invoke(gameObject, new object[] { _meshRendererType });

            var unityMesh = Activator.CreateInstance(_meshType);
            ApplyMeshData(unityMesh, model.Mesh, true);

            _meshFilterSharedMesh.SetValue(meshFilter, unityMesh, null);

            var shader = _shaderFind.Invoke(null, new object[] { "Standard" });
            if (shader == null)
            {
                shader = _shaderFind.Invoke(null, new object[] { "Transparent/Diffuse" });
            }

            var materialCount = model.Mesh != null && model.Mesh.HasSubmeshes
                ? model.Mesh.Submeshes.Length
                : 1;
            var materials = Array.CreateInstance(_materialType, materialCount);
            for (var i = 0; i < materialCount; i++)
            {
                materials.SetValue(Activator.CreateInstance(_materialType, new object[] { shader }), i);
            }

            if (_meshRendererMaterials != null)
            {
                _meshRendererMaterials.SetValue(meshRenderer, materials, null);
            }
            else if (materialCount > 0)
            {
                _meshRendererMaterial.SetValue(meshRenderer, materials.GetValue(0), null);
            }

            ApplyModelMaterialState(meshRenderer, model);

            return gameObject;
        }

        /// <summary>
        /// Flips the winding order of all triangles in the mesh attached to the given GameObject.
        /// Swaps the 2nd and 3rd vertex of each triangle, converting RH CCW ↔ LH CW.
        /// </summary>
        public void FlipMeshWinding(object gameObject)
        {
            if (gameObject == null || !IsAvailable)
            {
                return;
            }

            var meshFilter = _gameObjectGetComponent.Invoke(gameObject, new object[] { _meshFilterType });
            if (meshFilter == null)
            {
                return;
            }

            var meshObj = _meshFilterSharedMesh.GetValue(meshFilter, null);
            if (meshObj == null)
            {
                return;
            }

            var typedMesh = meshObj as Mesh;
            if (typedMesh != null)
            {
                var submeshCount = Math.Max(typedMesh.subMeshCount, 1);
                for (var submesh = 0; submesh < submeshCount; submesh++)
                {
                    var triangles = typedMesh.GetTriangles(submesh);
                    if (triangles == null || triangles.Length < 3)
                    {
                        continue;
                    }

                    for (var i = 0; i + 2 < triangles.Length; i += 3)
                    {
                        var tmp = triangles[i + 1];
                        triangles[i + 1] = triangles[i + 2];
                        triangles[i + 2] = tmp;
                    }

                    typedMesh.SetTriangles(triangles, submesh);
                }

                typedMesh.RecalculateNormals();
                typedMesh.RecalculateBounds();
                return;
            }

            // Reflection fallback path
            if (_meshTriangles == null)
            {
                return;
            }

            var tris = _meshTriangles.GetValue(meshObj, null) as int[];
            if (tris == null || tris.Length < 3)
            {
                return;
            }

            for (var i = 0; i + 2 < tris.Length; i += 3)
            {
                var tmp = tris[i + 1];
                tris[i + 1] = tris[i + 2];
                tris[i + 2] = tmp;
            }

            _meshTriangles.SetValue(meshObj, tris, null);

            if (_meshRecalculateNormals != null)
            {
                _meshRecalculateNormals.Invoke(meshObj, null);
            }

            if (_meshRecalculateBounds != null)
            {
                _meshRecalculateBounds.Invoke(meshObj, null);
            }
        }

        /// <summary>
        /// Sets backface culling on the model material.
        /// doubleSided=true disables culling (_Cull=0), doubleSided=false enables back-culling (_Cull=2).
        /// </summary>
        public void SetMaterialCulling(object gameObject, bool doubleSided)
        {
            if (gameObject == null || !IsAvailable)
            {
                return;
            }

            var renderer = _gameObjectGetComponent.Invoke(gameObject, new object[] { _meshRendererType });
            if (renderer == null)
            {
                return;
            }

            if (_materialSetInt == null)
            {
                return;
            }

            Array materials = null;
            if (_meshRendererMaterials != null)
            {
                materials = _meshRendererMaterials.GetValue(renderer, null) as Array;
            }
            if (materials == null || materials.Length == 0)
            {
                var material = _meshRendererMaterial.GetValue(renderer, null);
                if (material == null)
                {
                    return;
                }
                materials = Array.CreateInstance(_materialType, 1);
                materials.SetValue(material, 0);
            }

            for (var i = 0; i < materials.Length; i++)
            {
                try
                {
                    // 0 = Off (double-sided), 2 = Back (single-sided, Unity default)
                    _materialSetInt.Invoke(materials.GetValue(i), new object[] { "_Cull", doubleSided ? 0 : 2 });
                }
                catch (Exception)
                {
                    // Shader may not support _Cull property; ignore.
                }
            }
        }

        public void ApplyTransform(object gameObject, ReferenceModelTransform transform)
        {
            if (gameObject == null || _gameObjectTransform == null || _vector3Type == null)
            {
                return;
            }

            var transformObj = _gameObjectTransform.GetValue(gameObject, null);
            if (transformObj == null)
            {
                return;
            }

            var transformType = transformObj.GetType();
            var posProp = transformType.GetProperty("position");
            var eulerProp = transformType.GetProperty("eulerAngles");
            var scaleProp = transformType.GetProperty("localScale");

            if (posProp != null)
            {
                posProp.SetValue(transformObj, CreateVector3(transform.Position.X, transform.Position.Y, transform.Position.Z), null);
            }
            if (eulerProp != null)
            {
                eulerProp.SetValue(transformObj, CreateVector3(transform.RotationEuler.X, transform.RotationEuler.Y, transform.RotationEuler.Z), null);
            }
            if (scaleProp != null)
            {
                scaleProp.SetValue(transformObj, CreateVector3(transform.Scale.X, transform.Scale.Y, transform.Scale.Z), null);
            }
        }

        public void ApplyOpacity(object gameObject, float opacity)
        {
            if (gameObject == null || !IsAvailable)
            {
                return;
            }

            var renderer = _gameObjectGetComponent.Invoke(gameObject, new object[] { _meshRendererType });
            if (renderer == null)
            {
                return;
            }

            var material = _meshRendererMaterial.GetValue(renderer, null);
            if (material == null)
            {
                return;
            }

            if (_materialColor == null)
            {
                return;
            }

            var current = _materialColor.GetValue(material, null);
            if (current == null)
            {
                var fallbackColor = Activator.CreateInstance(_colorType, new object[] { 1f, 1f, 1f, opacity });
                _materialColor.SetValue(material, fallbackColor, null);
                return;
            }

            var colorType = current.GetType();
            var r = ReadColorChannel(current, colorType, "r");
            var g = ReadColorChannel(current, colorType, "g");
            var b = ReadColorChannel(current, colorType, "b");

            var updated = Activator.CreateInstance(_colorType, new object[] { r, g, b, opacity });
            _materialColor.SetValue(material, updated, null);
        }

        private static float ReadColorChannel(object colorInstance, Type colorType, string channel)
        {
            var property = colorType.GetProperty(channel);
            if (property != null)
            {
                return Convert.ToSingle(property.GetValue(colorInstance, null), CultureInfo.InvariantCulture);
            }

            var field = colorType.GetField(channel);
            if (field != null)
            {
                return Convert.ToSingle(field.GetValue(colorInstance), CultureInfo.InvariantCulture);
            }

            return 1f;
        }

        public void ApplyVisualMode(object gameObject, ReferenceModel model, bool windingFlipped)
        {
            if (gameObject == null || model == null || !IsAvailable)
            {
                return;
            }

            var meshFilter = _gameObjectGetComponent.Invoke(gameObject, new object[] { _meshFilterType });
            var renderer = _gameObjectGetComponent.Invoke(gameObject, new object[] { _meshRendererType });
            if (meshFilter == null || renderer == null)
            {
                return;
            }

            var mesh = _meshFilterSharedMesh.GetValue(meshFilter, null);
            if (mesh == null)
            {
                return;
            }

            if (model.SliceMode == ReferenceSliceMode.All)
            {
                SliceCacheEntry existing;
                if (_sliceCache.TryGetValue(model.Id, out existing))
                {
                    var restoreWatch = System.Diagnostics.Stopwatch.StartNew();
                    ApplyMeshData(mesh, model.Mesh, true);
                    if (windingFlipped)
                    {
                        FlipMeshWinding(gameObject);
                    }
                    restoreWatch.Stop();
                    DebugLog.Write(
                        "Slice restore model=" + model.Id +
                        " mode=All" +
                        " srcV=" + (model.Mesh != null && model.Mesh.Vertices != null ? model.Mesh.Vertices.Length : 0) +
                        " srcT=" + (model.Mesh != null && model.Mesh.Triangles != null ? model.Mesh.Triangles.Length / 3 : 0) +
                        " applyMs=" + restoreWatch.ElapsedMilliseconds);
                }

                _sliceCache.Remove(model.Id);
                RemoveSliceOutline(model.Id);
                ApplyModelMaterialState(renderer, model);
                ApplyFeatureEdges(gameObject, model, model.Mesh);
                return;
            }

            var sliceSignature = GetSliceSignature(model);
            var sliceChanged = false;
            SliceCacheEntry cachedSlice;
            if (!_sliceCache.TryGetValue(model.Id, out cachedSlice) || cachedSlice.Signature != sliceSignature)
            {
                var totalWatch = System.Diagnostics.Stopwatch.StartNew();
                var inputWatch = System.Diagnostics.Stopwatch.StartNew();
                var sliceInputMesh = GetSliceInputMesh(model);
                inputWatch.Stop();

                var buildWatch = System.Diagnostics.Stopwatch.StartNew();
                var visibleMesh = BuildSlicedMesh(model, sliceInputMesh);
                buildWatch.Stop();

                var outlineWatch = System.Diagnostics.Stopwatch.StartNew();
                var outline = BuildSliceOutlineData(sliceInputMesh, model);
                outlineWatch.Stop();

                var applyMeshWatch = System.Diagnostics.Stopwatch.StartNew();
                cachedSlice = new SliceCacheEntry(sliceSignature, visibleMesh, outline.Item1, outline.Item2);
                _sliceCache[model.Id] = cachedSlice;
                ApplyMeshData(mesh, visibleMesh, true);
                if (windingFlipped)
                {
                    FlipMeshWinding(gameObject);
                }
                applyMeshWatch.Stop();

                sliceChanged = true;
                totalWatch.Stop();

                var sourceVertices = model.Mesh != null && model.Mesh.Vertices != null ? model.Mesh.Vertices.Length : 0;
                var sourceTriangles = model.Mesh != null && model.Mesh.Triangles != null ? model.Mesh.Triangles.Length / 3 : 0;
                var inputTriangles = sliceInputMesh != null && sliceInputMesh.Triangles != null ? sliceInputMesh.Triangles.Length / 3 : 0;
                var outputVertices = visibleMesh.Vertices != null ? visibleMesh.Vertices.Length : 0;
                var outputTriangles = visibleMesh.Triangles != null ? visibleMesh.Triangles.Length / 3 : 0;
                var outlineSegments = cachedSlice.OutlineIndices.Length / 2;
                var simplifiedInput = inputTriangles < sourceTriangles;

                DebugLog.Write(
                    "Slice rebuild model=" + model.Id +
                    " mode=" + model.SliceMode +
                    " side=" + model.SliceSide +
                    " srcV=" + sourceVertices +
                    " srcT=" + sourceTriangles +
                    " inputT=" + inputTriangles +
                    " simplified=" + simplifiedInput +
                    " outV=" + outputVertices +
                    " outT=" + outputTriangles +
                    " outlineSeg=" + outlineSegments +
                    " inputMs=" + inputWatch.ElapsedMilliseconds +
                    " buildMs=" + buildWatch.ElapsedMilliseconds +
                    " outlineMs=" + outlineWatch.ElapsedMilliseconds +
                    " applyMs=" + applyMeshWatch.ElapsedMilliseconds +
                    " totalMs=" + totalWatch.ElapsedMilliseconds);
            }

            if (sliceChanged || cachedSlice != null)
            {
                ApplySliceOutline(gameObject, model, cachedSlice, true);
            }

            ApplyModelMaterialState(renderer, model);
            ApplyFeatureEdges(gameObject, model, cachedSlice != null ? cachedSlice.Mesh : null);
        }

        private void ApplyModelMaterialState(object renderer, ReferenceModel model)
        {
            if (renderer == null || model == null)
            {
                return;
            }

            Array materials = null;
            if (_meshRendererMaterials != null)
            {
                materials = _meshRendererMaterials.GetValue(renderer, null) as Array;
            }

            if (materials == null || materials.Length == 0)
            {
                var single = _meshRendererMaterial.GetValue(renderer, null);
                if (single == null)
                {
                    return;
                }

                materials = Array.CreateInstance(_materialType, 1);
                materials.SetValue(single, 0);
            }

            var isWireframe = model.DisplayMode == ReferenceDisplayMode.Wireframe;
            var isTransparent = model.DisplayMode == ReferenceDisplayMode.Mixed;
            SetRendererEnabled(renderer, !isWireframe || model.RenderTextures);
            if (isWireframe && !model.RenderTextures)
            {
                // Pure feature-line mode: removing the surface renderer also removes
                // its depth-only black layer, leaving every extracted edge visible.
                return;
            }

            for (var i = 0; i < materials.Length; i++)
            {
                var material = materials.GetValue(i);
                var materialName = model.Mesh != null &&
                                   model.Mesh.HasSubmeshes &&
                                   i < model.Mesh.Submeshes.Length
                    ? model.Mesh.Submeshes[i].MaterialName
                    : string.Empty;
                var submesh = model.Mesh != null &&
                              model.Mesh.HasSubmeshes &&
                              i < model.Mesh.Submeshes.Length
                    ? model.Mesh.Submeshes[i]
                    : null;
                var definition = FindMaterialDefinition(model.Materials, materialName);
                var authoredOpacity = definition != null ? definition.Opacity : 1f;
                // Outer shell disables only Stencil's global transparency. Authored
                // MTL transparency (d/Tr), such as glass, remains part of the model.
                var materialIsTransparent =
                    isTransparent ||
                    (model.DisplayMode == ReferenceDisplayMode.OuterShell &&
                     authoredOpacity < 0.9999f);
                // Preserve the original, proven Transparent/Diffuse path for every
                // material that actually needs blending. Opaque shell materials keep
                // Standard and depth writing, avoiding unnecessary sorting artifacts.
                var shaderName = materialIsTransparent ? "Transparent/Diffuse" : "Standard";
                var alpha = model.DisplayMode == ReferenceDisplayMode.OuterShell
                    ? authoredOpacity
                    : model.Opacity * model.TintColor.W * authoredOpacity;
                var texturePath = submesh != null &&
                                  !string.IsNullOrWhiteSpace(submesh.DiffuseTextureOverridePath)
                    ? submesh.DiffuseTextureOverridePath
                    : (definition != null ? definition.DiffuseTexturePath : null);
                var texture = !isWireframe &&
                              model.RenderTextures &&
                              !string.IsNullOrWhiteSpace(texturePath)
                    ? LoadTexture(texturePath)
                    : null;

                if (isWireframe)
                {
                    ApplyMaterialState(material, shaderName, 0f, 0f, 0f, alpha);
                    SetMainTexture(material, null);
                    ConfigureStandardMaterial(material, true);
                    if (_materialSetInt != null)
                    {
                        // Invisible surface still writes depth so rear feature edges do
                        // not bleed through the front of the model.
                        _materialSetInt.Invoke(material, new object[] { "_ZWrite", 1 });
                    }
                    if (_materialRenderQueue != null)
                    {
                        _materialRenderQueue.SetValue(material, 1999, null);
                    }
                }
                else if (texture != null)
                {
                    // Match the OBJ/MTL material model used by Blender: map_Kd is
                    // multiplied by the material's authored Kd. The user's palette
                    // remains a fallback only and never tints an image texture.
                    var textureColor = definition != null &&
                                       definition.HasExplicitDiffuseColor
                        ? definition.DiffuseColor
                        : Float3.One;
                    ApplyMaterialState(
                        material,
                        shaderName,
                        textureColor.X * _modelBrightness,
                        textureColor.Y * _modelBrightness,
                        textureColor.Z * _modelBrightness,
                        alpha);
                    // Changing shader can clear or remap material properties in Unity.
                    // Bind _MainTex only after the final shader has been assigned.
                    SetMainTexture(material, texture);
                    if (materialIsTransparent)
                    {
                        UseShaderDefaultRenderQueue(material);
                    }
                    else
                    {
                        ConfigureStandardMaterial(material, false);
                    }
                }
                else
                {
                    // Preserve authored MTL Kd colors for material-only components.
                    // The palette is only the fallback for genuinely uncolored parts,
                    // or for every part when texture rendering is disabled.
                    var useAuthoredColor =
                        model.RenderTextures &&
                        definition != null &&
                        definition.HasExplicitDiffuseColor;
                    var surfaceColor = useAuthoredColor
                        ? definition.DiffuseColor
                        : new Float3(
                            model.TintColor.X,
                            model.TintColor.Y,
                            model.TintColor.Z);
                    ApplyMaterialState(
                        material,
                        shaderName,
                        surfaceColor.X * _modelBrightness,
                        surfaceColor.Y * _modelBrightness,
                        surfaceColor.Z * _modelBrightness,
                        alpha);
                    SetMainTexture(material, null);
                    if (materialIsTransparent)
                    {
                        UseShaderDefaultRenderQueue(material);
                    }
                    else
                    {
                        ConfigureStandardMaterial(material, false);
                    }
                }

            }
        }

        private void SetRendererEnabled(object renderer, bool enabled)
        {
            if (renderer == null || _meshRendererEnabled == null)
            {
                return;
            }

            try
            {
                _meshRendererEnabled.SetValue(renderer, enabled, null);
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Could not update reference surface visibility. " + ex.Message);
            }
        }

        private static ReferenceMaterialDefinition FindMaterialDefinition(
            ReferenceMaterialDefinition[] definitions,
            string name)
        {
            if (definitions == null)
            {
                return null;
            }

            for (var i = 0; i < definitions.Length; i++)
            {
                if (definitions[i] != null &&
                    string.Equals(definitions[i].Name, name ?? string.Empty, StringComparison.Ordinal))
                {
                    return definitions[i];
                }
            }

            return null;
        }

        private void ApplyMaterialState(object material, string shaderName, float r, float g, float b, float a)
        {
            if (material == null || !IsAvailable)
            {
                return;
            }

            var shader = _shaderFind.Invoke(null, new object[] { shaderName });
            if (shader == null)
            {
                shader = _shaderFind.Invoke(null, new object[] { "Standard" });
            }

            if (_materialShader != null && shader != null)
            {
                _materialShader.SetValue(material, shader, null);
            }

            if (_materialColor != null)
            {
                var color = Activator.CreateInstance(_colorType, new object[] { r, g, b, a });
                _materialColor.SetValue(material, color, null);
            }
        }

        private void ConfigureStandardMaterial(object material, bool transparent)
        {
            if (material == null)
            {
                return;
            }

            try
            {
                if (_materialSetFloat != null)
                {
                    _materialSetFloat.Invoke(material, new object[] { "_Mode", transparent ? 2f : 0f });
                }
                if (_materialSetInt != null)
                {
                    // Standard shader blend modes: One=1, Zero=0,
                    // SrcAlpha=5, OneMinusSrcAlpha=10.
                    _materialSetInt.Invoke(material, new object[] { "_SrcBlend", transparent ? 5 : 1 });
                    _materialSetInt.Invoke(material, new object[] { "_DstBlend", transparent ? 10 : 0 });
                    _materialSetInt.Invoke(material, new object[] { "_ZWrite", transparent ? 0 : 1 });

                    // Mixed winding is common in imported reference models. Rendering
                    // both sides prevents entire parts or only half a model disappearing.
                    _materialSetInt.Invoke(material, new object[] { "_Cull", 0 });
                }
                if (_materialSetOverrideTag != null)
                {
                    _materialSetOverrideTag.Invoke(
                        material,
                        new object[] { "RenderType", transparent ? "Transparent" : string.Empty });
                }
                if (_materialDisableKeyword != null)
                {
                    _materialDisableKeyword.Invoke(material, new object[] { "_ALPHATEST_ON" });
                    _materialDisableKeyword.Invoke(material, new object[] { "_ALPHAPREMULTIPLY_ON" });
                    if (!transparent)
                    {
                        _materialDisableKeyword.Invoke(material, new object[] { "_ALPHABLEND_ON" });
                    }
                }
                if (transparent && _materialEnableKeyword != null)
                {
                    _materialEnableKeyword.Invoke(material, new object[] { "_ALPHABLEND_ON" });
                }
                if (_materialRenderQueue != null)
                {
                    _materialRenderQueue.SetValue(material, transparent ? 3000 : -1, null);
                }
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Could not configure double-sided reference material. " + ex.Message);
            }
        }

        private void UseShaderDefaultRenderQueue(object material)
        {
            if (material == null || _materialRenderQueue == null)
            {
                return;
            }

            try
            {
                // -1 removes any explicit queue left by Standard/wireframe mode and
                // lets Transparent/Diffuse use the exact shader-defined render state
                // used by the pre-texture implementation.
                _materialRenderQueue.SetValue(material, -1, null);
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Could not restore transparent shader render queue. " + ex.Message);
            }
        }

        private void SetMainTexture(object material, object texture)
        {
            if (material == null || _materialMainTexture == null)
            {
                return;
            }

            _materialMainTexture.SetValue(material, texture, null);
        }

        private object LoadTexture(string texturePath)
        {
            if (_texture2DType == null || string.IsNullOrWhiteSpace(texturePath))
            {
                return null;
            }

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(texturePath);
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Invalid OBJ texture path: " + texturePath + ". " + ex.Message);
                return null;
            }

            object cached;
            if (_textureCache.TryGetValue(fullPath, out cached))
            {
                return cached;
            }

            if (!File.Exists(fullPath))
            {
                if (_missingTexturePaths.Add(fullPath))
                {
                    DebugLog.WriteWarning("OBJ diffuse texture not found: " + fullPath);
                }
                return null;
            }

            object texture = null;
            try
            {
                texture = Activator.CreateInstance(_texture2DType, new object[] { 2, 2 });
                var imageBytes = File.ReadAllBytes(fullPath);
                object loadResult = null;
                EnsureImageConversionLoader();
                if (_textureLoadImage != null)
                {
                    loadResult = _textureLoadImage.Invoke(texture, new object[] { imageBytes });
                }
                else if (_imageConversionLoadImage != null)
                {
                    var parameters = _imageConversionLoadImage.GetParameters();
                    loadResult = parameters.Length >= 3
                        ? _imageConversionLoadImage.Invoke(null, new[] { texture, imageBytes, (object)false })
                        : _imageConversionLoadImage.Invoke(null, new[] { texture, imageBytes });
                }
                else
                {
                    throw new MissingMethodException("Unity Texture2D.LoadImage/ImageConversion.LoadImage is unavailable.");
                }

                if (loadResult is bool && !(bool)loadResult)
                {
                    throw new InvalidDataException("Unity rejected the image data.");
                }

                _textureCache[fullPath] = texture;
                DebugLog.Write("OBJ texture loaded: " + Path.GetFileName(fullPath));
                return texture;
            }
            catch (Exception ex)
            {
                if (texture != null)
                {
                    Destroy(texture);
                }
                DebugLog.WriteWarning("Failed to load OBJ texture " + fullPath + ". " + ex.Message);
                return null;
            }
        }

        public void ClearTextureCache()
        {
            foreach (var texture in _textureCache.Values)
            {
                Destroy(texture);
            }
            _textureCache.Clear();
            _missingTexturePaths.Clear();
        }

        public void ForgetSliceCache(Guid modelId)
        {
            _sliceCache.Remove(modelId);
            _sliceInputMeshCache.Remove(modelId);
            _featureEdgeCache.Remove(modelId);

            object outlineObject;
            if (_sliceOutlineObjects.TryGetValue(modelId, out outlineObject))
            {
                Destroy(outlineObject);
                _sliceOutlineObjects.Remove(modelId);
            }

            RemoveFeatureEdgeObject(modelId);
        }

        public void ClearDeferredNormalMeshes()
        {
            _deferredNormalMeshes.Clear();
            _deferredNormalMeshSet.Clear();
        }

        public void ApplySelectionGizmo(object referenceObject, ReferenceModel model, float axisLength, int activeAxis, int hoveredAxis, int gizmoMode)
        {
            if (referenceObject == null || model == null || !IsAvailable)
            {
                HideSelectionGizmo();
                return;
            }

            EnsureSelectionGizmo();
            if (_selectionGizmoRoot == null)
            {
                return;
            }

            ApplyGizmoRootTransform(
                _selectionGizmoRoot,
                CalculateModelWorldCenter(model),
                gizmoMode == 1 ? model.Transform.RotationEuler : Float3.Zero);
            var width = Mathf.Clamp(axisLength * 0.025f, 0.025f, 0.12f);
            var centerRadius = width * 1.35f;
            var axisStart = centerRadius * 0.35f;
            var xColor = GetAxisDisplayColor(0, activeAxis, hoveredAxis, new Float4(1f, 0.12f, 0.08f, 1f));
            var yColor = GetAxisDisplayColor(1, activeAxis, hoveredAxis, new Float4(0.15f, 1f, 0.18f, 1f));
            var zColor = GetAxisDisplayColor(2, activeAxis, hoveredAxis, new Float4(0.2f, 0.48f, 1f, 1f));
            var activeWidth = width * 1.25f;
            var updateGeometry = Math.Abs(axisLength - _lastGizmoAxisLength) > 0.001f || activeAxis != _lastGizmoActiveAxis || hoveredAxis != _lastGizmoHoveredAxis || gizmoMode != _lastGizmoMode;
            if (!updateGeometry)
            {
                return;
            }

            if (gizmoMode == 0)
            {
                var arrowLength = Mathf.Max(axisLength * 0.62f, centerRadius * 2.8f);
                ApplyGizmoAxis(_selectionGizmoAxes[0], new Float3(axisStart, 0f, 0f), new Float3(arrowLength, 0f, 0f), activeAxis == 0 || hoveredAxis == 0 ? activeWidth : width, xColor, updateGeometry);
                ApplyGizmoAxis(_selectionGizmoAxes[1], new Float3(0f, axisStart, 0f), new Float3(0f, arrowLength, 0f), activeAxis == 1 || hoveredAxis == 1 ? activeWidth : width, yColor, updateGeometry);
                ApplyGizmoAxis(_selectionGizmoAxes[2], new Float3(0f, 0f, axisStart), new Float3(0f, 0f, arrowLength), activeAxis == 2 || hoveredAxis == 2 ? activeWidth : width, zColor, updateGeometry);
            }
            else
            {
                var ringRadius = axisLength * RotationGizmoRadiusScale;
                ApplyGizmoRing(_selectionGizmoAxes[0], 0, ringRadius, activeAxis == 0 || hoveredAxis == 0 ? activeWidth : width, xColor, updateGeometry);
                ApplyGizmoRing(_selectionGizmoAxes[1], 1, ringRadius, activeAxis == 1 || hoveredAxis == 1 ? activeWidth : width, yColor, updateGeometry);
                ApplyGizmoRing(_selectionGizmoAxes[2], 2, ringRadius, activeAxis == 2 || hoveredAxis == 2 ? activeWidth : width, zColor, updateGeometry);
            }
            ApplyGizmoCenter(_selectionGizmoCenter, centerRadius * 3f, new Float4(1f, 0.92f, 0.15f, 1f), updateGeometry);
            _lastGizmoAxisLength = axisLength;
            _lastGizmoActiveAxis = activeAxis;
            _lastGizmoHoveredAxis = hoveredAxis;
            _lastGizmoMode = gizmoMode;
        }

        public void ApplySliceGizmo(ReferenceModel model, bool planeA, float axisLength, int activeAxis, int hoveredAxis, Float3 localPosition, Float3 planeEuler, bool showPreview)
        {
            if (model == null || !IsAvailable)
            {
                HideSelectionGizmo();
                return;
            }

            EnsureSelectionGizmo();
            if (_selectionGizmoRoot == null) return;

            var modelRotation = Quaternion.Euler(model.Transform.RotationEuler.X, model.Transform.RotationEuler.Y, model.Transform.RotationEuler.Z);
            var scaledPosition = new Vector3(localPosition.X * model.Transform.Scale.X, localPosition.Y * model.Transform.Scale.Y, localPosition.Z * model.Transform.Scale.Z);
            var worldPosition = new Vector3(model.Transform.Position.X, model.Transform.Position.Y, model.Transform.Position.Z) + modelRotation * scaledPosition;
            var worldRotation = modelRotation * Quaternion.Euler(planeEuler.X, planeEuler.Y, planeEuler.Z);
            var worldEuler = worldRotation.eulerAngles;

            var updateGeometry = Math.Abs(axisLength - _lastGizmoAxisLength) > 0.001f || activeAxis != _lastGizmoActiveAxis || hoveredAxis != _lastGizmoHoveredAxis || _lastGizmoMode != 2;
            // Slice plane position and rotation can change every drag frame even
            // while the gizmo geometry itself is unchanged.
            ApplyGizmoRootTransform(_selectionGizmoRoot, ToFloat3(worldPosition), ToFloat3(worldEuler));

            if (!updateGeometry)
            {
                return;
            }

            var width = Mathf.Clamp(axisLength * 0.025f, 0.025f, 0.12f);
            var activeWidth = width * 1.3f;
            var ringRadius = axisLength * SliceRotationGizmoRadiusScale;
            var normalLength = axisLength * 0.72f;
            var planeColor = planeA ? new Float4(1f, 0.2f, 0.72f, 1f) : new Float4(0.05f, 0.95f, 0.9f, 1f);
            var xColor = GetAxisDisplayColor(0, activeAxis, hoveredAxis, new Float4(1f, 0.45f, 0.05f, 1f));
            var yColor = GetAxisDisplayColor(1, activeAxis, hoveredAxis, new Float4(0.65f, 0.25f, 1f, 1f));
            var zColor = GetAxisDisplayColor(2, activeAxis, hoveredAxis, new Float4(0.15f, 0.85f, 1f, 1f));
            ApplyGizmoRing(_selectionGizmoAxes[0], 0, ringRadius, activeAxis == 0 || hoveredAxis == 0 ? activeWidth : width, xColor, true);
            ApplyGizmoRing(_selectionGizmoAxes[1], 1, ringRadius, activeAxis == 1 || hoveredAxis == 1 ? activeWidth : width, yColor, true);
            ApplyGizmoRing(_selectionGizmoAxes[2], 2, ringRadius, activeAxis == 2 || hoveredAxis == 2 ? activeWidth : width, zColor, true);
            ApplyGizmoAxis(_selectionGizmoCenter, new Float3(width * 0.5f, 0f, 0f), new Float3(normalLength, 0f, 0f), activeAxis == 3 || hoveredAxis == 3 ? activeWidth * 1.35f : width * 1.2f, planeColor, true);
            var sx = Math.Abs(model.MeshBoundsSize.X * model.Transform.Scale.X);
            var sy = Math.Abs(model.MeshBoundsSize.Y * model.Transform.Scale.Y);
            var sz = Math.Abs(model.MeshBoundsSize.Z * model.Transform.Scale.Z);
            var previewRadius = Mathf.Max(0.25f, (float)Math.Sqrt(sx * sx + sy * sy + sz * sz) * 0.58f);
            ApplySlicePlanePreview(_slicePlanePreview, previewRadius, new Float4(planeColor.X, planeColor.Y, planeColor.Z, 0.18f), showPreview);
            _lastGizmoAxisLength = axisLength;
            _lastGizmoActiveAxis = activeAxis;
            _lastGizmoHoveredAxis = hoveredAxis;
            _lastGizmoMode = 2;
        }

        public void InvalidateSelectionGizmoGeometry()
        {
            _lastGizmoAxisLength = -1f;
            _lastGizmoActiveAxis = -2;
            _lastGizmoHoveredAxis = -2;
            _lastGizmoMode = -1;
        }

        private static Float4 GetAxisDisplayColor(int axis, int activeAxis, int hoveredAxis, Float4 baseColor)
        {
            if (activeAxis >= 0 && axis != activeAxis)
            {
                return new Float4(baseColor.X, baseColor.Y, baseColor.Z, 0.25f);
            }

            if (axis == activeAxis || axis == hoveredAxis)
            {
                return new Float4(Mathf.Min(baseColor.X + 0.25f, 1f), Mathf.Min(baseColor.Y + 0.25f, 1f), Mathf.Min(baseColor.Z + 0.25f, 1f), 1f);
            }

            return baseColor;
        }

        public void HideSelectionGizmo()
        {
            if (_selectionGizmoRoot == null)
            {
                return;
            }

            Destroy(_selectionGizmoRoot);
            _selectionGizmoRoot = null;
            for (var i = 0; i < _selectionGizmoAxes.Length; i++)
            {
                _selectionGizmoAxes[i] = null;
            }
            _selectionGizmoCenter = null;
            _slicePlanePreview = null;
            InvalidateSelectionGizmoGeometry();
        }

        private void EnsureSelectionGizmo()
        {
            if (_selectionGizmoRoot != null)
            {
                return;
            }

            _selectionGizmoRoot = Activator.CreateInstance(_gameObjectType, new object[] { "Stencil-SelectionGizmo" });
            for (var i = 0; i < _selectionGizmoAxes.Length; i++)
            {
                _selectionGizmoAxes[i] = CreateGizmoAxisObject(_selectionGizmoRoot, i);
            }
            _selectionGizmoCenter = CreateGizmoAxisObject(_selectionGizmoRoot, 3);
            _slicePlanePreview = CreateGizmoAxisObject(_selectionGizmoRoot, 4);
        }

        private static void ApplySlicePlanePreview(object previewObject, float halfSize, Float4 color, bool visible)
        {
            var gameObject = previewObject as GameObject;
            if (gameObject == null) return;
            var meshFilter = gameObject.GetComponent<MeshFilter>();
            var renderer = gameObject.GetComponent<MeshRenderer>();
            if (meshFilter == null || renderer == null || meshFilter.sharedMesh == null) return;
            renderer.enabled = visible;
            if (!visible) return;
            meshFilter.sharedMesh.vertices = new[]
            {
                new Vector3(0f, -halfSize, -halfSize), new Vector3(0f, halfSize, -halfSize),
                new Vector3(0f, halfSize, halfSize), new Vector3(0f, -halfSize, halfSize)
            };
            meshFilter.sharedMesh.triangles = new[] { 0, 1, 2, 0, 2, 3, 2, 1, 0, 3, 2, 0 };
            meshFilter.sharedMesh.RecalculateBounds();
            renderer.material.color = new Color(color.X, color.Y, color.Z, color.W);
        }

        private object CreateGizmoAxisObject(object parentObject, int axisIndex)
        {
            var axisObject = Activator.CreateInstance(_gameObjectType, new object[] { "Stencil-SelectionGizmo-Axis" + axisIndex.ToString(CultureInfo.InvariantCulture) });
            var addComponent = _gameObjectType.GetMethod("AddComponent", new[] { typeof(Type) });
            var meshFilter = addComponent.Invoke(axisObject, new object[] { _meshFilterType });
            var meshRenderer = addComponent.Invoke(axisObject, new object[] { _meshRendererType });
            if (meshFilter == null || meshRenderer == null)
            {
                return null;
            }

            var mesh = Activator.CreateInstance(_meshType);
            _meshFilterSharedMesh.SetValue(meshFilter, mesh, null);

            if (_shaderFind == null)
            {
                DebugLog.WriteWarning("Cannot create the selection gizmo: Shader.Find is unavailable.");
                return null;
            }

            // Internal-Colored exposes the render-state properties needed for a stable
            // editor overlay. Unlike particle shaders, it does not depend on particle data.
            var shader = _shaderFind.Invoke(null, new object[] { "Hidden/Internal-Colored" });
            if (shader == null)
            {
                shader = _shaderFind.Invoke(null, new object[] { "Unlit/Color" });
            }
            if (shader == null)
            {
                shader = _shaderFind.Invoke(null, new object[] { "Standard" });
            }
            if (shader == null)
            {
                shader = _shaderFind.Invoke(null, new object[] { "Legacy Shaders/Diffuse" });
            }
            if (shader == null)
            {
                shader = _shaderFind.Invoke(null, new object[] { "Diffuse" });
            }
            if (shader == null)
            {
                shader = _shaderFind.Invoke(null, new object[] { "Particles/Alpha Blended" });
            }

            if (shader == null)
            {
                DebugLog.WriteWarning("Cannot create the selection gizmo: no compatible shader was found.");
                return null;
            }

            try
            {
                var material = Activator.CreateInstance(_materialType, new object[] { shader });
                if (material == null)
                {
                    DebugLog.WriteWarning("Cannot create the selection gizmo: material creation failed.");
                    return null;
                }

                if (axisIndex == 4)
                {
                    ConfigureSlicePreviewMaterial(material);
                }
                else
                {
                    ConfigureSelectionGizmoMaterial(material, axisIndex == 3);
                }
                _meshRendererMaterial.SetValue(meshRenderer, material, null);
                SetRendererSortingOrder(meshRenderer, axisIndex == 4 ? 0 : (axisIndex == 3 ? 32001 : 32000));
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Cannot create the selection gizmo material. " + ex.Message);
                return null;
            }

            AttachChildToParent(axisObject, parentObject);
            return axisObject;
        }

        private void ApplyGizmoRootTransform(object rootObject, Float3 position, Float3 rotationEuler)
        {
            if (rootObject == null || _gameObjectTransform == null)
            {
                return;
            }

            var transformObj = _gameObjectTransform.GetValue(rootObject, null);
            if (transformObj == null)
            {
                return;
            }

            var transformType = transformObj.GetType();
            var posProp = transformType.GetProperty("position");
            var eulerProp = transformType.GetProperty("eulerAngles");
            var scaleProp = transformType.GetProperty("localScale");

            if (posProp != null)
            {
                posProp.SetValue(transformObj, CreateVector3(position.X, position.Y, position.Z), null);
            }
            if (eulerProp != null)
            {
                eulerProp.SetValue(transformObj, CreateVector3(rotationEuler.X, rotationEuler.Y, rotationEuler.Z), null);
            }
            if (scaleProp != null)
            {
                scaleProp.SetValue(transformObj, GetCachedOneVector3(), null);
            }
        }

        private void ApplyGizmoAxis(object axisObject, Float3 start, Float3 end, float width, Float4 color, bool updateGeometry)
        {
            if (axisObject == null || !IsAvailable)
            {
                return;
            }

            var meshFilter = _gameObjectGetComponent.Invoke(axisObject, new object[] { _meshFilterType });
            var renderer = _gameObjectGetComponent.Invoke(axisObject, new object[] { _meshRendererType });
            if (meshFilter == null)
            {
                return;
            }

            if (renderer != null)
            {
                var material = _meshRendererMaterial.GetValue(renderer, null);
                ApplyMaterialColor(material, color.X, color.Y, color.Z, color.W);
                ConfigureSelectionGizmoMaterial(material, false);
            }

            if (updateGeometry)
            {
                var mesh = _meshFilterSharedMesh.GetValue(meshFilter, null);
                if (mesh == null)
                {
                    mesh = Activator.CreateInstance(_meshType);
                    _meshFilterSharedMesh.SetValue(meshFilter, mesh, null);
                }

                var axisMesh = BuildArrowMesh(start, end, width);
                ApplyMeshData(mesh, axisMesh, false);
            }
        }

        private static ReferenceMeshData BuildArrowMesh(Float3 start, Float3 end, float width)
        {
            var a = new Vector3(start.X, start.Y, start.Z);
            var tip = new Vector3(end.X, end.Y, end.Z);
            var dir = tip - a;
            if (dir.sqrMagnitude < 1e-12f)
            {
                return new ReferenceMeshData(new Float3[0], new int[0]);
            }

            var length = dir.magnitude;
            dir /= length;

            var side1 = Vector3.Cross(dir, Vector3.up);
            if (side1.sqrMagnitude < 1e-12f)
            {
                side1 = Vector3.Cross(dir, Vector3.right);
            }
            side1.Normalize();
            var side2 = Vector3.Cross(dir, side1).normalized;

            var shaftHalf = Math.Max(width, SliceOutlineThinThreshold) * 0.42f;
            var headHalf = Math.Max(width, SliceOutlineThinThreshold) * 0.96f;
            var shaftLength = Math.Max(length * 0.58f, shaftHalf * 2f);
            if (shaftLength >= length)
            {
                shaftLength = length * 0.72f;
            }

            var shaftTip = a + (dir * shaftLength);
            var headBase = shaftTip;

            side1 *= 1f;
            side2 *= 1f;

            Vector3[] BuildSquare(Vector3 center, float half)
            {
                var s1 = side1 * half;
                var s2 = side2 * half;
                return new[]
                {
                    center - s1 - s2,
                    center + s1 - s2,
                    center + s1 + s2,
                    center - s1 + s2
                };
            }

            var shaftStart = BuildSquare(a, shaftHalf);
            var shaftEnd = BuildSquare(shaftTip, shaftHalf);
            var headRing = BuildSquare(headBase, headHalf);

            var vertices = new List<Float3>(13)
            {
                ToFloat3(shaftStart[0]), ToFloat3(shaftStart[1]), ToFloat3(shaftStart[2]), ToFloat3(shaftStart[3]),
                ToFloat3(shaftEnd[0]), ToFloat3(shaftEnd[1]), ToFloat3(shaftEnd[2]), ToFloat3(shaftEnd[3]),
                ToFloat3(headRing[0]), ToFloat3(headRing[1]), ToFloat3(headRing[2]), ToFloat3(headRing[3]),
                ToFloat3(tip)
            };

            var triangles = new List<int>(BoxTriangles());
            AddQuad(triangles, 4, 5, 9, 8);
            AddQuad(triangles, 5, 6, 10, 9);
            AddQuad(triangles, 6, 7, 11, 10);
            AddQuad(triangles, 7, 4, 8, 11);
            triangles.Add(8);
            triangles.Add(9);
            triangles.Add(12);
            triangles.Add(9);
            triangles.Add(10);
            triangles.Add(12);
            triangles.Add(10);
            triangles.Add(11);
            triangles.Add(12);
            triangles.Add(11);
            triangles.Add(8);
            triangles.Add(12);

            return new ReferenceMeshData(vertices.ToArray(), triangles.ToArray());
        }

        private void ApplyGizmoRing(object ringObject, int axisIndex, float radius, float width, Float4 color, bool updateGeometry)
        {
            if (ringObject == null || !IsAvailable)
            {
                return;
            }

            var meshFilter = _gameObjectGetComponent.Invoke(ringObject, new object[] { _meshFilterType });
            var renderer = _gameObjectGetComponent.Invoke(ringObject, new object[] { _meshRendererType });
            if (meshFilter == null)
            {
                return;
            }

            if (renderer != null)
            {
                var material = _meshRendererMaterial.GetValue(renderer, null);
                ApplyMaterialColor(material, color.X, color.Y, color.Z, color.W);
                ConfigureSelectionGizmoMaterial(material, false);
            }

            if (updateGeometry)
            {
                var mesh = _meshFilterSharedMesh.GetValue(meshFilter, null);
                if (mesh == null)
                {
                    mesh = Activator.CreateInstance(_meshType);
                    _meshFilterSharedMesh.SetValue(meshFilter, mesh, null);
                }

                ApplyMeshData(mesh, BuildRingMesh(axisIndex, radius, width, 64), false);
            }
        }

        private void ApplyGizmoCenter(object centerObject, float size, Float4 color, bool updateGeometry)
        {
            if (centerObject == null || !IsAvailable)
            {
                return;
            }

            var meshFilter = _gameObjectGetComponent.Invoke(centerObject, new object[] { _meshFilterType });
            var renderer = _gameObjectGetComponent.Invoke(centerObject, new object[] { _meshRendererType });
            if (meshFilter == null)
            {
                return;
            }

            if (renderer != null)
            {
                var material = _meshRendererMaterial.GetValue(renderer, null);
                ApplyMaterialColor(material, color.X, color.Y, color.Z, color.W);
                ConfigureSelectionGizmoMaterial(material, true);
            }

            if (updateGeometry)
            {
                var mesh = _meshFilterSharedMesh.GetValue(meshFilter, null);
                if (mesh == null)
                {
                    mesh = Activator.CreateInstance(_meshType);
                    _meshFilterSharedMesh.SetValue(meshFilter, mesh, null);
                }

                ApplyMeshData(mesh, BuildSphereMesh(size * 0.5f, 24, 16), false);
            }
        }

        private void ConfigureSelectionGizmoMaterial(object material, bool isCenter)
        {
            if (material == null)
            {
                return;
            }

            ConfigureOutlineMaterialDoubleSided(material);
            // UnityEngine.Rendering.CompareFunction.Always = 8. Disable depth writes so
            // parts cannot hide the gizmo and the gizmo does not affect scene rendering.
            SetMaterialInt(material, "_ZTest", 8);
            SetMaterialInt(material, "_ZWrite", 0);
            SetMaterialFloat(material, "_ZTest", 8f);
            SetMaterialFloat(material, "_ZWrite", 0f);
            SetMaterialRenderQueue(material, isCenter ? 4001 : 4000);
        }

        private void ConfigureSlicePreviewMaterial(object material)
        {
            if (material == null) return;
            ConfigureOutlineMaterialDoubleSided(material);
            SetMaterialInt(material, "_SrcBlend", 5);
            SetMaterialInt(material, "_DstBlend", 10);
            SetMaterialInt(material, "_ZTest", 4);
            SetMaterialInt(material, "_ZWrite", 0);
            SetMaterialFloat(material, "_ZTest", 4f);
            SetMaterialFloat(material, "_ZWrite", 0f);
            SetMaterialRenderQueue(material, 3000);
        }

        private void SetRendererSortingOrder(object renderer, int sortingOrder)
        {
            if (renderer == null || _meshRendererSortingOrder == null || !_meshRendererSortingOrder.CanWrite)
            {
                return;
            }

            try
            {
                _meshRendererSortingOrder.SetValue(renderer, sortingOrder, null);
            }
            catch (Exception)
            {
            }
        }

        private void SetMaterialInt(object material, string propertyName, int value)
        {
            if (material == null || _materialSetInt == null)
            {
                return;
            }

            try
            {
                _materialSetInt.Invoke(material, new object[] { propertyName, value });
            }
            catch (Exception)
            {
            }
        }

        private void SetMaterialFloat(object material, string propertyName, float value)
        {
            if (material == null || _materialSetFloat == null)
            {
                return;
            }

            try
            {
                _materialSetFloat.Invoke(material, new object[] { propertyName, value });
            }
            catch (Exception)
            {
            }
        }

        private void SetMaterialRenderQueue(object material, int renderQueue)
        {
            if (material == null || _materialRenderQueue == null)
            {
                return;
            }

            try
            {
                _materialRenderQueue.SetValue(material, renderQueue, null);
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Failed to set gizmo material render queue. " + ex.Message);
            }
        }

        private static Float3 CalculateModelWorldCenter(ReferenceModel model)
        {
            if (model == null)
            {
                return model != null ? model.Transform.Position : Float3.Zero;
            }

            return model.Transform.Position;
        }

        private static ReferenceMeshData BuildBoxSegmentMesh(Float3 start, Float3 end, float width)
        {
            var a = new Vector3(start.X, start.Y, start.Z);
            var b = new Vector3(end.X, end.Y, end.Z);
            var dir = b - a;
            if (dir.sqrMagnitude < 1e-12f)
            {
                return new ReferenceMeshData(new Float3[0], new int[0]);
            }

            dir.Normalize();
            var side1 = Vector3.Cross(dir, Vector3.up);
            if (side1.sqrMagnitude < 1e-12f)
            {
                side1 = Vector3.Cross(dir, Vector3.right);
            }
            side1.Normalize();
            var side2 = Vector3.Cross(dir, side1).normalized;
            var half = Math.Max(width, SliceOutlineThinThreshold) * 0.5f;
            side1 *= half;
            side2 *= half;

            var points = new[]
            {
                a - side1 - side2,
                a + side1 - side2,
                a + side1 + side2,
                a - side1 + side2,
                b - side1 - side2,
                b + side1 - side2,
                b + side1 + side2,
                b - side1 + side2
            };

            return new ReferenceMeshData(ToFloat3Array(points), BoxTriangles());
        }

        private static ReferenceMeshData BuildCubeMesh(float size)
        {
            var half = Math.Max(size, SliceOutlineThinThreshold) * 0.5f;
            var points = new[]
            {
                new Vector3(-half, -half, -half),
                new Vector3(half, -half, -half),
                new Vector3(half, half, -half),
                new Vector3(-half, half, -half),
                new Vector3(-half, -half, half),
                new Vector3(half, -half, half),
                new Vector3(half, half, half),
                new Vector3(-half, half, half)
            };

            return new ReferenceMeshData(ToFloat3Array(points), BoxTriangles());
        }

        private static ReferenceMeshData BuildSphereMesh(float radius, int segments, int rings)
        {
            radius = Math.Max(radius, SliceOutlineThinThreshold);
            segments = Math.Max(segments, 8);
            rings = Math.Max(rings, 4);

            var vertices = new List<Float3>((rings + 1) * (segments + 1));
            var triangles = new List<int>(rings * segments * 6);

            for (var ring = 0; ring <= rings; ring++)
            {
                var v = (float)ring / rings;
                var phi = v * Mathf.PI;
                var y = Mathf.Cos(phi) * radius;
                var ringRadius = Mathf.Sin(phi) * radius;

                for (var segment = 0; segment <= segments; segment++)
                {
                    var u = (float)segment / segments;
                    var theta = u * Mathf.PI * 2f;
                    var x = Mathf.Cos(theta) * ringRadius;
                    var z = Mathf.Sin(theta) * ringRadius;
                    vertices.Add(new Float3(x, y, z));
                }
            }

            for (var ring = 0; ring < rings; ring++)
            {
                for (var segment = 0; segment < segments; segment++)
                {
                    var a = ring * (segments + 1) + segment;
                    var b = a + segments + 1;
                    var c = b + 1;
                    var d = a + 1;

                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(c);
                    triangles.Add(a);
                    triangles.Add(c);
                    triangles.Add(d);
                }
            }

            return new ReferenceMeshData(vertices.ToArray(), triangles.ToArray());
        }

        private static ReferenceMeshData BuildRingMesh(int axisIndex, float radius, float width, int segments)
        {
            radius = Math.Max(radius, SliceOutlineThinThreshold);
            width = Math.Max(width, SliceOutlineThinThreshold);
            segments = Math.Max(segments, 16);

            var vertices = new List<Float3>(segments * 4);
            var triangles = new List<int>(segments * 12);
            Vector3 a;
            Vector3 b;
            Vector3 normal;
            GetRingBasis(axisIndex, out a, out b, out normal);
            var half = width * 0.5f;

            for (var i = 0; i < segments; i++)
            {
                var t = ((float)i / segments) * Mathf.PI * 2f;
                var radial = (a * Mathf.Cos(t)) + (b * Mathf.Sin(t));
                var center = radial * radius;
                vertices.Add(ToFloat3(center - (radial * half) - (normal * half)));
                vertices.Add(ToFloat3(center + (radial * half) - (normal * half)));
                vertices.Add(ToFloat3(center + (radial * half) + (normal * half)));
                vertices.Add(ToFloat3(center - (radial * half) + (normal * half)));
            }

            for (var i = 0; i < segments; i++)
            {
                var next = (i + 1) % segments;
                var bi0 = i * 4;
                var bn = next * 4;

                AddQuad(triangles, bi0, bi0 + 1, bn + 1, bn);
                AddQuad(triangles, bi0 + 3, bn + 3, bn + 2, bi0 + 2);
                AddQuad(triangles, bi0 + 1, bi0 + 2, bn + 2, bn + 1);
                AddQuad(triangles, bi0, bn, bn + 3, bi0 + 3);
            }

            return new ReferenceMeshData(vertices.ToArray(), triangles.ToArray());
        }

        private static void GetRingBasis(int axisIndex, out Vector3 a, out Vector3 b, out Vector3 normal)
        {
            if (axisIndex == 0)
            {
                a = Vector3.up;
                b = Vector3.forward;
                normal = Vector3.right;
                return;
            }

            if (axisIndex == 1)
            {
                a = Vector3.forward;
                b = Vector3.right;
                normal = Vector3.up;
                return;
            }

            a = Vector3.right;
            b = Vector3.up;
            normal = Vector3.forward;
        }

        private static Float3 ToFloat3(Vector3 point)
        {
            return new Float3(point.x, point.y, point.z);
        }

        private static void AddQuad(IList<int> triangles, int a, int b, int c, int d)
        {
            triangles.Add(a);
            triangles.Add(b);
            triangles.Add(c);
            triangles.Add(a);
            triangles.Add(c);
            triangles.Add(d);
        }

        private static Float3[] ToFloat3Array(Vector3[] points)
        {
            var result = new Float3[points.Length];
            for (var i = 0; i < points.Length; i++)
            {
                result[i] = new Float3(points[i].x, points[i].y, points[i].z);
            }

            return result;
        }

        private static int[] BoxTriangles()
        {
            return new[]
            {
                0, 2, 1, 0, 3, 2,
                4, 5, 6, 4, 6, 7,
                0, 1, 5, 0, 5, 4,
                1, 2, 6, 1, 6, 5,
                2, 3, 7, 2, 7, 6,
                3, 0, 4, 3, 4, 7
            };
        }

        public void ProcessDeferredNormals(int maxMeshesPerTick, long maxMilliseconds)
        {
            if (maxMeshesPerTick <= 0 || _deferredNormalMeshes.Count == 0)
            {
                return;
            }

            var watch = System.Diagnostics.Stopwatch.StartNew();
            var processed = 0;

            while (processed < maxMeshesPerTick && _deferredNormalMeshes.Count > 0)
            {
                if (maxMilliseconds > 0 && watch.ElapsedMilliseconds >= maxMilliseconds)
                {
                    break;
                }

                var mesh = _deferredNormalMeshes.Dequeue();
                if (mesh == null)
                {
                    continue;
                }

                _deferredNormalMeshSet.Remove(mesh);
                try
                {
                    mesh.RecalculateNormals();
                    mesh.RecalculateBounds();
                }
                catch (Exception ex)
                {
                    DebugLog.WriteWarning("Deferred normal update failed: " + ex.Message);
                }

                processed++;
            }
        }

        private void EnqueueDeferredNormals(Mesh mesh)
        {
            if (mesh == null)
            {
                return;
            }

            if (_deferredNormalMeshSet.Add(mesh))
            {
                _deferredNormalMeshes.Enqueue(mesh);
            }
        }

        private static int GetSliceSignature(ReferenceModel model)
        {
            unchecked
            {
                var hash = 17;
                hash = (hash * 31) + model.SliceMode.GetHashCode();
                hash = (hash * 31) + model.SliceSide.GetHashCode();
                hash = (hash * 31) + model.SlicePlane1Position.X.GetHashCode();
                hash = (hash * 31) + model.SlicePlane1Position.Y.GetHashCode();
                hash = (hash * 31) + model.SlicePlane1Position.Z.GetHashCode();
                hash = (hash * 31) + model.SlicePlane1RotationEuler.X.GetHashCode();
                hash = (hash * 31) + model.SlicePlane1RotationEuler.Y.GetHashCode();
                hash = (hash * 31) + model.SlicePlane1RotationEuler.Z.GetHashCode();
                hash = (hash * 31) + model.SlicePlane2Position.X.GetHashCode();
                hash = (hash * 31) + model.SlicePlane2Position.Y.GetHashCode();
                hash = (hash * 31) + model.SlicePlane2Position.Z.GetHashCode();
                hash = (hash * 31) + model.SlicePlane2RotationEuler.X.GetHashCode();
                hash = (hash * 31) + model.SlicePlane2RotationEuler.Y.GetHashCode();
                hash = (hash * 31) + model.SlicePlane2RotationEuler.Z.GetHashCode();
                return hash;
            }
        }

        private ReferenceMeshData GetSliceInputMesh(ReferenceModel model)
        {
            return model != null ? model.Mesh : null;
        }

        private static int GetSourceMeshSignature(ReferenceMeshData mesh)
        {
            if (mesh == null)
            {
                return 0;
            }

            unchecked
            {
                var hash = 17;
                hash = (hash * 31) + (mesh.Vertices != null ? mesh.Vertices.Length : 0);
                hash = (hash * 31) + (mesh.Triangles != null ? mesh.Triangles.Length : 0);
                return hash;
            }
        }

        private static ReferenceMeshData BuildDecimatedMesh(ReferenceMeshData source, int maxTriangles)
        {
            if (source == null || source.Vertices == null || source.Triangles == null || source.Triangles.Length < 3)
            {
                return source ?? new ReferenceMeshData(new Float3[0], new int[0]);
            }

            var sourceTriangleCount = source.Triangles.Length / 3;
            if (sourceTriangleCount <= maxTriangles)
            {
                return source;
            }

            var stride = (int)Math.Ceiling((double)sourceTriangleCount / maxTriangles);
            if (stride < 1)
            {
                stride = 1;
            }

            var keptTriangleCount = (sourceTriangleCount + stride - 1) / stride;
            var resultVertices = new List<Float3>(keptTriangleCount * 3);
            var resultTriangles = new List<int>(keptTriangleCount * 3);

            for (var tri = 0; tri < sourceTriangleCount; tri += stride)
            {
                var baseIndex = tri * 3;
                var ia = source.Triangles[baseIndex];
                var ib = source.Triangles[baseIndex + 1];
                var ic = source.Triangles[baseIndex + 2];

                var va = source.Vertices[ia];
                var vb = source.Vertices[ib];
                var vc = source.Vertices[ic];

                resultVertices.Add(va);
                resultTriangles.Add(resultVertices.Count - 1);
                resultVertices.Add(vb);
                resultTriangles.Add(resultVertices.Count - 1);
                resultVertices.Add(vc);
                resultTriangles.Add(resultVertices.Count - 1);
            }

            return new ReferenceMeshData(resultVertices.ToArray(), resultTriangles.ToArray());
        }

        private void ApplyMeshData(object unityMesh, ReferenceMeshData mesh, bool preferFastPath)
        {
            if (unityMesh == null || mesh == null)
            {
                return;
            }

            var typedMesh = unityMesh as Mesh;
            if (typedMesh != null)
            {
                if (mesh.Vertices.Length > 65535)
                {
                    try
                    {
                        typedMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                    }
                    catch (Exception ex)
                    {
                        DebugLog.WriteWarning("Index format UInt32 is unavailable; continuing with default format. " + ex.Message);
                    }
                }

                var unityVertices = new Vector3[mesh.Vertices.Length];
                for (var i = 0; i < mesh.Vertices.Length; i++)
                {
                    var v = mesh.Vertices[i];
                    unityVertices[i] = new Vector3(v.X, v.Y, v.Z);
                }

                typedMesh.Clear();
                typedMesh.vertices = unityVertices;
                if (mesh.HasUVs)
                {
                    var unityUVs = new Vector2[mesh.UVs.Length];
                    for (var i = 0; i < mesh.UVs.Length; i++)
                    {
                        unityUVs[i] = new Vector2(mesh.UVs[i].X, mesh.UVs[i].Y);
                    }
                    typedMesh.uv = unityUVs;
                }

                if (mesh.HasNormals)
                {
                    var unityNormals = new Vector3[mesh.Normals.Length];
                    for (var i = 0; i < mesh.Normals.Length; i++)
                    {
                        unityNormals[i] = new Vector3(mesh.Normals[i].X, mesh.Normals[i].Y, mesh.Normals[i].Z);
                    }
                    typedMesh.normals = unityNormals;
                }

                if (mesh.HasSubmeshes)
                {
                    typedMesh.subMeshCount = mesh.Submeshes.Length;
                    for (var i = 0; i < mesh.Submeshes.Length; i++)
                    {
                        typedMesh.SetTriangles(mesh.Submeshes[i].Triangles, i);
                    }
                }
                else
                {
                    typedMesh.triangles = mesh.Triangles ?? new int[0];
                }

                if (!mesh.HasNormals)
                {
                    var shouldRecalculateNormalsDirect = !preferFastPath || mesh.Vertices.Length <= FastPathNormalLimitVertices;
                    if (shouldRecalculateNormalsDirect)
                    {
                        typedMesh.RecalculateNormals();
                    }
                    else
                    {
                        DebugLog.Write(
                            "Mesh fast path: skipped RecalculateNormals vertices=" + mesh.Vertices.Length +
                            " triangles=" + (mesh.Triangles != null ? mesh.Triangles.Length / 3 : 0));
                        EnqueueDeferredNormals(typedMesh);
                    }
                }

                typedMesh.RecalculateBounds();
                return;
            }

            if (_meshIndexFormat != null && _indexFormatType != null && mesh.Vertices.Length > 65535)
            {
                try
                {
                    var uint32Value = Enum.Parse(_indexFormatType, "UInt32");
                    _meshIndexFormat.SetValue(unityMesh, uint32Value, null);
                }
                catch (Exception ex)
                {
                    DebugLog.WriteWarning("Index format UInt32 is unavailable; continuing with default format. " + ex.Message);
                }
            }

            var verticesArray = Array.CreateInstance(_vector3Type, mesh.Vertices.Length);
            for (var i = 0; i < mesh.Vertices.Length; i++)
            {
                var v = mesh.Vertices[i];
                var unityVector = CreateVector3(v.X, v.Y, v.Z);
                verticesArray.SetValue(unityVector, i);
            }

            if (_meshClear != null)
            {
                _meshClear.Invoke(unityMesh, null);
            }
            _meshVertices.SetValue(unityMesh, verticesArray, null);
            if (mesh.HasUVs && _meshUV != null && _vector2Type != null)
            {
                var uvArray = Array.CreateInstance(_vector2Type, mesh.UVs.Length);
                for (var i = 0; i < mesh.UVs.Length; i++)
                {
                    uvArray.SetValue(
                        Activator.CreateInstance(_vector2Type, new object[] { mesh.UVs[i].X, mesh.UVs[i].Y }),
                        i);
                }
                _meshUV.SetValue(unityMesh, uvArray, null);
            }

            if (mesh.HasNormals && _meshNormals != null)
            {
                var normalArray = Array.CreateInstance(_vector3Type, mesh.Normals.Length);
                for (var i = 0; i < mesh.Normals.Length; i++)
                {
                    var normal = mesh.Normals[i];
                    normalArray.SetValue(CreateVector3(normal.X, normal.Y, normal.Z), i);
                }
                _meshNormals.SetValue(unityMesh, normalArray, null);
            }

            if (mesh.HasSubmeshes && _meshSubMeshCount != null && _meshSetTriangles != null)
            {
                _meshSubMeshCount.SetValue(unityMesh, mesh.Submeshes.Length, null);
                for (var i = 0; i < mesh.Submeshes.Length; i++)
                {
                    _meshSetTriangles.Invoke(unityMesh, new object[] { mesh.Submeshes[i].Triangles, i });
                }
            }
            else
            {
                _meshTriangles.SetValue(unityMesh, mesh.Triangles, null);
            }

            var shouldRecalculateNormals = !mesh.HasNormals &&
                                           (!preferFastPath || mesh.Vertices.Length <= FastPathNormalLimitVertices);
            if (_meshRecalculateNormals != null && shouldRecalculateNormals)
            {
                _meshRecalculateNormals.Invoke(unityMesh, null);
            }
            else if (_meshRecalculateNormals != null && !mesh.HasNormals)
            {
                DebugLog.Write(
                    "Mesh fast path: skipped RecalculateNormals vertices=" + mesh.Vertices.Length +
                    " triangles=" + (mesh.Triangles != null ? mesh.Triangles.Length / 3 : 0));
            }

            if (_meshRecalculateBounds != null)
            {
                _meshRecalculateBounds.Invoke(unityMesh, null);
            }
        }

        private void ApplySliceOutline(object parentObject, ReferenceModel model, SliceCacheEntry cache, bool updateGeometry = true)
        {
            if (model.SliceMode == ReferenceSliceMode.All || cache == null || cache.OutlineVertices.Length < 2 || cache.OutlineIndices.Length < 2)
            {
                RemoveSliceOutline(model.Id);
                return;
            }

            object outlineObject;
            if (!_sliceOutlineObjects.TryGetValue(model.Id, out outlineObject) || outlineObject == null)
            {
                outlineObject = CreateSliceOutlineObject(parentObject, model.Id, model);
                if (outlineObject == null)
                {
                    return;
                }

                _sliceOutlineObjects[model.Id] = outlineObject;
            }

            if (!IsAvailable)
            {
                return;
            }

            var meshFilter = _gameObjectGetComponent.Invoke(outlineObject, new object[] { _meshFilterType });
            var renderer = _gameObjectGetComponent.Invoke(outlineObject, new object[] { _meshRendererType });
            if (meshFilter == null)
            {
                return;
            }

            if (renderer != null)
            {
                var material = _meshRendererMaterial.GetValue(renderer, null);
                ConfigureOutlineMaterialDoubleSided(material);
                ApplyMaterialColor(material, model.SliceOutlineColor.X, model.SliceOutlineColor.Y, model.SliceOutlineColor.Z, model.SliceOutlineColor.W);
            }

            var outlineMesh = _meshFilterSharedMesh.GetValue(meshFilter, null);
            if (outlineMesh == null)
            {
                outlineMesh = Activator.CreateInstance(_meshType);
                _meshFilterSharedMesh.SetValue(meshFilter, outlineMesh, null);
            }

            if (updateGeometry)
            {
                ApplyLineMeshData(outlineMesh, cache.OutlineVertices, cache.OutlineIndices, model.SliceOutlineWidth, model);
            }
        }

        private object CreateSliceOutlineObject(object parentObject, Guid modelId, ReferenceModel model)
        {
            if (parentObject == null || !IsAvailable)
            {
                return null;
            }

            var outlineObject = Activator.CreateInstance(_gameObjectType, new object[] { "Stencil-SliceOutline-" + modelId });
            var meshFilter = _gameObjectAddComponent.Invoke(outlineObject, new object[] { _meshFilterType });
            var meshRenderer = _gameObjectAddComponent.Invoke(outlineObject, new object[] { _meshRendererType });
            if (meshFilter == null || meshRenderer == null)
            {
                return null;
            }

            var outlineMesh = Activator.CreateInstance(_meshType);
            _meshFilterSharedMesh.SetValue(meshFilter, outlineMesh, null);

            if (_shaderFind == null)
            {
                return null;
            }

            var shader = _shaderFind.Invoke(null, new object[] { "Unlit/Color" });
            if (shader == null)
            {
                shader = _shaderFind.Invoke(null, new object[] { "Legacy Shaders/Particles/Additive" });
            }
            if (shader == null)
            {
                shader = _shaderFind.Invoke(null, new object[] { "Standard" });
            }

            var material = Activator.CreateInstance(_materialType, new object[] { shader });
            var color = model != null ? model.SliceOutlineColor : new Float4(1f, 0.42f, 0.08f, 1f);
            ConfigureOutlineMaterialDoubleSided(material);
            ApplyMaterialColor(material, color.X, color.Y, color.Z, color.W);
            _meshRendererMaterial.SetValue(meshRenderer, material, null);

            AttachChildToParent(outlineObject, parentObject);
            return outlineObject;
        }

        private void AttachChildToParent(object childObject, object parentObject)
        {
            if (childObject == null || parentObject == null || _gameObjectTransform == null)
            {
                return;
            }

            var childTransform = _gameObjectTransform.GetValue(childObject, null);
            var parentTransform = _gameObjectTransform.GetValue(parentObject, null);
            if (childTransform == null || parentTransform == null)
            {
                return;
            }

            var childTransformType = childTransform.GetType();
            var setParentMethod = childTransformType.GetMethod("SetParent", new[] { parentTransform.GetType(), typeof(bool) });
            if (setParentMethod != null)
            {
                setParentMethod.Invoke(childTransform, new[] { parentTransform, (object)false });
            }

            var localPosProp = childTransformType.GetProperty("localPosition");
            var localEulerProp = childTransformType.GetProperty("localEulerAngles");
            var localScaleProp = childTransformType.GetProperty("localScale");

            if (localPosProp != null)
            {
                localPosProp.SetValue(childTransform, GetCachedZeroVector3(), null);
            }
            if (localEulerProp != null)
            {
                localEulerProp.SetValue(childTransform, GetCachedZeroVector3(), null);
            }
            if (localScaleProp != null)
            {
                localScaleProp.SetValue(childTransform, GetCachedOneVector3(), null);
            }
        }

        private void ApplyLineMeshData(object unityMesh, Float3[] vertices, int[] indices, float width, ReferenceModel model)
        {
            if (unityMesh == null)
            {
                return;
            }

            var typedMesh = unityMesh as Mesh;
            if (typedMesh != null)
            {
                typedMesh.Clear();

                if (vertices == null || indices == null || vertices.Length < 2 || indices.Length < 2)
                {
                    return;
                }

                if (width <= SliceOutlineThinThreshold)
                {
                    ApplyThinLineMeshTyped(typedMesh, vertices, indices);
                }
                else
                {
                    ApplyThickLineMeshTyped(typedMesh, vertices, indices, width, model);
                }

                typedMesh.RecalculateBounds();
                return;
            }

            var clearMethod = _meshClear;
            if (clearMethod != null)
            {
                clearMethod.Invoke(unityMesh, null);
            }

            if (vertices == null || indices == null || vertices.Length < 2 || indices.Length < 2)
            {
                return;
            }

            var indexFormatProperty = _meshType.GetProperty("indexFormat");
            if (indexFormatProperty != null && _indexFormatType != null && vertices.Length > 65535)
            {
                try
                {
                    var uint32Value = Enum.Parse(_indexFormatType, "UInt32");
                    indexFormatProperty.SetValue(unityMesh, uint32Value, null);
                }
                catch (Exception ex)
                {
                    DebugLog.WriteWarning("Line mesh index format UInt32 is unavailable; continuing with default format. " + ex.Message);
                }
            }

            var verticesArray = Array.CreateInstance(_vector3Type, vertices.Length);
            for (var i = 0; i < vertices.Length; i++)
            {
                var v = vertices[i];
                var unityVector = Activator.CreateInstance(_vector3Type, new object[] { v.X, v.Y, v.Z });
                verticesArray.SetValue(unityVector, i);
            }

            _meshType.GetProperty("vertices").SetValue(unityMesh, verticesArray, null);

            var setIndices = _meshTopologyType != null
                ? _meshType.GetMethod("SetIndices", new[] { typeof(int[]), _meshTopologyType, typeof(int) })
                : null;
            if (setIndices != null)
            {
                var linesTopology = Enum.Parse(_meshTopologyType, "Lines");
                setIndices.Invoke(unityMesh, new object[] { indices, linesTopology, 0 });
            }
            else
            {
                _meshType.GetProperty("triangles").SetValue(unityMesh, new int[0], null);
            }

            var recalcBounds = _meshType.GetMethod("RecalculateBounds", Type.EmptyTypes);
            if (recalcBounds != null)
            {
                recalcBounds.Invoke(unityMesh, null);
            }
        }

        private static void ApplyThinLineMeshTyped(Mesh mesh, Float3[] vertices, int[] indices)
        {
            if (vertices.Length > 65535)
            {
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }

            var unityVertices = new Vector3[vertices.Length];
            for (var i = 0; i < vertices.Length; i++)
            {
                var v = vertices[i];
                unityVertices[i] = new Vector3(v.X, v.Y, v.Z);
            }

            mesh.vertices = unityVertices;
            mesh.SetIndices(indices, MeshTopology.Lines, 0);
        }

        private static void ApplyThickLineMeshTyped(Mesh mesh, Float3[] vertices, int[] indices, float width, ReferenceModel model)
        {
            var segmentCount = indices.Length / 2;
            if (segmentCount <= 0)
            {
                return;
            }

            var resultVertices = new List<Vector3>(segmentCount * 4);
            var resultTriangles = new List<int>(segmentCount * 6);
            var worldHalf = Math.Max(width, SliceOutlineThinThreshold) * 0.5f;

            for (var i = 0; i + 1 < indices.Length; i += 2)
            {
                var ai = indices[i];
                var bi = indices[i + 1];
                if (ai < 0 || bi < 0 || ai >= vertices.Length || bi >= vertices.Length)
                {
                    continue;
                }

                var a = new Vector3(vertices[ai].X, vertices[ai].Y, vertices[ai].Z);
                var b = new Vector3(vertices[bi].X, vertices[bi].Y, vertices[bi].Z);
                var dir = b - a;
                if (dir.sqrMagnitude < 1e-12f)
                {
                    continue;
                }

                var side = GetOutlineSegmentSideVector(model, a, b, dir);
                if (side.sqrMagnitude < 1e-12f)
                {
                    continue;
                }

                side.Normalize();
                var localHalf = worldHalf;
                if (model != null)
                {
                    var scale = model.Transform.Scale;
                    var scaleAlongSide = Mathf.Sqrt(
                        (side.x * scale.X) * (side.x * scale.X) +
                        (side.y * scale.Y) * (side.y * scale.Y) +
                        (side.z * scale.Z) * (side.z * scale.Z));
                    localHalf = worldHalf / Mathf.Max(scaleAlongSide, 0.000001f);
                }
                side *= localHalf;
                var removedDirection = GetOutlineRemovedDirection(model, a, b);
                if (removedDirection.sqrMagnitude > 1e-12f)
                {
                    var bias = removedDirection.normalized * Mathf.Max(localHalf * 0.35f, 0.00005f);
                    a += bias;
                    b += bias;
                }

                var v0 = a - side;
                var v1 = a + side;
                var v2 = b + side;
                var v3 = b - side;

                var baseIndex = resultVertices.Count;
                resultVertices.Add(v0);
                resultVertices.Add(v1);
                resultVertices.Add(v2);
                resultVertices.Add(v3);

                if (model == null || model.SliceSide == ReferenceSliceSide.Positive)
                {
                    resultTriangles.Add(baseIndex);
                    resultTriangles.Add(baseIndex + 1);
                    resultTriangles.Add(baseIndex + 2);
                    resultTriangles.Add(baseIndex);
                    resultTriangles.Add(baseIndex + 2);
                    resultTriangles.Add(baseIndex + 3);
                }
                else
                {
                    resultTriangles.Add(baseIndex + 2);
                    resultTriangles.Add(baseIndex + 1);
                    resultTriangles.Add(baseIndex);
                    resultTriangles.Add(baseIndex + 3);
                    resultTriangles.Add(baseIndex + 2);
                    resultTriangles.Add(baseIndex);
                }
            }

            if (resultVertices.Count == 0)
            {
                return;
            }

            if (resultVertices.Count > 65535)
            {
                mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            }

            mesh.vertices = resultVertices.ToArray();
            mesh.triangles = resultTriangles.ToArray();
        }

        private static Vector3 GetOutlineSegmentSideVector(ReferenceModel model, Vector3 a, Vector3 b, Vector3 dir)
        {
            var side = Vector3.zero;
            if (model != null)
            {
                var plane1NormalF = RotateVector(new Float3(1f, 0f, 0f), model.SlicePlane1RotationEuler);
                var plane1Normal = new Vector3(plane1NormalF.X, plane1NormalF.Y, plane1NormalF.Z);
                if (model.SliceMode == ReferenceSliceMode.Between)
                {
                    var midpoint = (a + b) * 0.5f;
                    var plane2NormalF = RotateVector(new Float3(1f, 0f, 0f), model.SlicePlane2RotationEuler);
                    var plane2Normal = new Vector3(plane2NormalF.X, plane2NormalF.Y, plane2NormalF.Z);

                    var plane1Point = new Vector3(model.SlicePlane1Position.X, model.SlicePlane1Position.Y, model.SlicePlane1Position.Z);
                    var plane2Point = new Vector3(model.SlicePlane2Position.X, model.SlicePlane2Position.Y, model.SlicePlane2Position.Z);
                    var d1 = Mathf.Abs(Vector3.Dot(midpoint - plane1Point, plane1Normal));
                    var d2 = Mathf.Abs(Vector3.Dot(midpoint - plane2Point, plane2Normal));
                    var chosen = d1 <= d2 ? plane1Normal : plane2Normal;
                    side = Vector3.Cross(chosen, dir);
                }
                else
                {
                    side = Vector3.Cross(plane1Normal, dir);
                }
            }

            if (side.sqrMagnitude < 1e-12f)
            {
                side = Vector3.Cross(dir, Vector3.up);
            }

            if (side.sqrMagnitude < 1e-12f)
            {
                side = Vector3.Cross(dir, Vector3.right);
            }

            return side;
        }

        private static Vector3 GetOutlineRemovedDirection(ReferenceModel model, Vector3 a, Vector3 b)
        {
            if (model == null) return Vector3.zero;
            var normal1F = RotateVector(new Float3(1f, 0f, 0f), model.SlicePlane1RotationEuler);
            var chosen = new Vector3(normal1F.X, normal1F.Y, normal1F.Z);
            if (model.SliceMode == ReferenceSliceMode.Between)
            {
                var normal2F = RotateVector(new Float3(1f, 0f, 0f), model.SlicePlane2RotationEuler);
                var normal2 = new Vector3(normal2F.X, normal2F.Y, normal2F.Z);
                var midpoint = (a + b) * 0.5f;
                var point1 = new Vector3(model.SlicePlane1Position.X, model.SlicePlane1Position.Y, model.SlicePlane1Position.Z);
                var point2 = new Vector3(model.SlicePlane2Position.X, model.SlicePlane2Position.Y, model.SlicePlane2Position.Z);
                if (Mathf.Abs(Vector3.Dot(midpoint - point2, normal2)) < Mathf.Abs(Vector3.Dot(midpoint - point1, chosen))) chosen = normal2;
            }

            return model.SliceSide == ReferenceSliceSide.Positive ? -chosen : chosen;
        }

        private void ApplyMaterialColor(object material, float r, float g, float b, float a)
        {
            if (material == null)
            {
                return;
            }

            var colorProperty = _materialType.GetProperty("color");
            if (colorProperty == null)
            {
                return;
            }

            var color = Activator.CreateInstance(_colorType, new object[] { r, g, b, a });
            colorProperty.SetValue(material, color, null);
        }

        private void ConfigureOutlineMaterialDoubleSided(object material)
        {
            if (material == null || _materialType == null)
            {
                return;
            }

            var setInt = _materialType.GetMethod("SetInt", new[] { typeof(string), typeof(int) });
            if (setInt == null)
            {
                return;
            }

            try
            {
                // Disable backface culling for common shader property names.
                setInt.Invoke(material, new object[] { "_Cull", 0 });
                setInt.Invoke(material, new object[] { "_CullMode", 0 });
                setInt.Invoke(material, new object[] { "_Culling", 0 });
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Failed to configure outline material culling. " + ex.Message);
            }
        }

        private void RemoveSliceOutline(Guid modelId)
        {
            object outlineObject;
            if (!_sliceOutlineObjects.TryGetValue(modelId, out outlineObject))
            {
                return;
            }

            Destroy(outlineObject);
            _sliceOutlineObjects.Remove(modelId);
        }

        private void ApplyFeatureEdges(object parentObject, ReferenceModel model, ReferenceMeshData source)
        {
            if (model == null || model.DisplayMode != ReferenceDisplayMode.Wireframe)
            {
                if (model != null)
                {
                    RemoveFeatureEdgeObject(model.Id);
                }
                return;
            }

            if (parentObject == null || source == null || !source.HasGeometry)
            {
                RemoveFeatureEdgeObject(model.Id);
                return;
            }

            FeatureEdgeCacheEntry cache;
            var geometryChanged = !_featureEdgeCache.TryGetValue(model.Id, out cache) ||
                                  !ReferenceEquals(cache.Source, source);
            if (geometryChanged)
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var edges = BuildFeatureEdgeData(source);
                cache = new FeatureEdgeCacheEntry(source, edges.Item1, edges.Item2);
                _featureEdgeCache[model.Id] = cache;
                watch.Stop();
                DebugLog.Write(
                    "Feature edges rebuilt model=" + model.Id +
                    " segments=" + (cache.Indices.Length / 2) +
                    " ms=" + watch.ElapsedMilliseconds);
            }

            if (cache.Indices.Length < 2)
            {
                RemoveFeatureEdgeObject(model.Id);
                return;
            }

            object edgeObject;
            var objectCreated = false;
            if (!_featureEdgeObjects.TryGetValue(model.Id, out edgeObject) || edgeObject == null)
            {
                edgeObject = CreateFeatureEdgeObject(parentObject, model.Id);
                if (edgeObject == null)
                {
                    return;
                }

                _featureEdgeObjects[model.Id] = edgeObject;
                objectCreated = true;
            }

            var meshFilter = _gameObjectGetComponent.Invoke(edgeObject, new object[] { _meshFilterType });
            var renderer = _gameObjectGetComponent.Invoke(edgeObject, new object[] { _meshRendererType });
            if (meshFilter == null)
            {
                return;
            }

            if (renderer != null)
            {
                var material = _meshRendererMaterial.GetValue(renderer, null);
                ConfigureFeatureEdgeMaterial(material);
                ApplyMaterialColor(
                    material,
                    model.TintColor.X,
                    model.TintColor.Y,
                    model.TintColor.Z,
                    1f);
            }

            if (objectCreated || geometryChanged)
            {
                var edgeMesh = _meshFilterSharedMesh.GetValue(meshFilter, null);
                if (edgeMesh == null)
                {
                    edgeMesh = Activator.CreateInstance(_meshType);
                    _meshFilterSharedMesh.SetValue(meshFilter, edgeMesh, null);
                }
                ApplyLineMeshData(edgeMesh, cache.Vertices, cache.Indices, 0f, null);
            }
        }

        private object CreateFeatureEdgeObject(object parentObject, Guid modelId)
        {
            if (parentObject == null || !IsAvailable || _shaderFind == null)
            {
                return null;
            }

            var edgeObject = Activator.CreateInstance(
                _gameObjectType,
                new object[] { "Stencil-FeatureEdges-" + modelId });
            var meshFilter = _gameObjectAddComponent.Invoke(edgeObject, new object[] { _meshFilterType });
            var meshRenderer = _gameObjectAddComponent.Invoke(edgeObject, new object[] { _meshRendererType });
            if (meshFilter == null || meshRenderer == null)
            {
                Destroy(edgeObject);
                return null;
            }

            var edgeMesh = Activator.CreateInstance(_meshType);
            _meshFilterSharedMesh.SetValue(meshFilter, edgeMesh, null);

            var shader = _shaderFind.Invoke(null, new object[] { "Unlit/Color" });
            if (shader == null)
            {
                shader = _shaderFind.Invoke(null, new object[] { "Legacy Shaders/Particles/Additive" });
            }
            if (shader == null)
            {
                shader = _shaderFind.Invoke(null, new object[] { "Standard" });
            }
            if (shader == null)
            {
                Destroy(edgeObject);
                return null;
            }

            var material = Activator.CreateInstance(_materialType, new object[] { shader });
            ConfigureFeatureEdgeMaterial(material);
            _meshRendererMaterial.SetValue(meshRenderer, material, null);
            if (_meshRendererSortingOrder != null)
            {
                _meshRendererSortingOrder.SetValue(meshRenderer, 20, null);
            }

            AttachChildToParent(edgeObject, parentObject);
            return edgeObject;
        }

        private void ConfigureFeatureEdgeMaterial(object material)
        {
            ConfigureOutlineMaterialDoubleSided(material);
            if (material == null)
            {
                return;
            }

            try
            {
                if (_materialSetInt != null)
                {
                    // Unity CompareFunction.LessEqual = 4. The invisible model
                    // surface wrote depth first, hiding feature edges on the rear.
                    _materialSetInt.Invoke(material, new object[] { "_ZTest", 4 });
                    _materialSetInt.Invoke(material, new object[] { "_ZWrite", 0 });
                }
                if (_materialSetFloat != null)
                {
                    _materialSetFloat.Invoke(material, new object[] { "_OffsetFactor", -1f });
                    _materialSetFloat.Invoke(material, new object[] { "_OffsetUnits", -1f });
                }
                if (_materialRenderQueue != null)
                {
                    _materialRenderQueue.SetValue(material, 3001, null);
                }
            }
            catch (Exception ex)
            {
                DebugLog.WriteWarning("Could not configure feature-edge material. " + ex.Message);
            }
        }

        private void RemoveFeatureEdgeObject(Guid modelId)
        {
            object edgeObject;
            if (!_featureEdgeObjects.TryGetValue(modelId, out edgeObject))
            {
                return;
            }

            Destroy(edgeObject);
            _featureEdgeObjects.Remove(modelId);
        }

        private static Tuple<Float3[], int[]> BuildFeatureEdgeData(ReferenceMeshData source)
        {
            if (source == null || source.Vertices == null || source.Vertices.Length == 0)
            {
                return new Tuple<Float3[], int[]>(new Float3[0], new int[0]);
            }

            var edges = new Dictionary<FeatureEdgeKey, FeatureEdgeInfo>();
            if (source.HasSubmeshes)
            {
                for (var materialIndex = 0; materialIndex < source.Submeshes.Length; materialIndex++)
                {
                    AddFeatureTriangles(
                        source.Vertices,
                        source.HasNormals ? source.Normals : null,
                        source.Submeshes[materialIndex].Triangles,
                        edges);
                }
            }
            else
            {
                AddFeatureTriangles(
                    source.Vertices,
                    source.HasNormals ? source.Normals : null,
                    source.Triangles,
                    edges);
            }

            var vertices = new List<Float3>();
            var indices = new List<int>();
            foreach (var pair in edges)
            {
                var edge = pair.Value;
                if (edge.FaceCount == 2 && !edge.IsSharp)
                {
                    continue;
                }

                if (indices.Count / 2 >= FeatureEdgeMaxSegments)
                {
                    DebugLog.WriteWarning(
                        "Feature-edge output capped at " + FeatureEdgeMaxSegments + " segments.");
                    break;
                }

                var baseIndex = vertices.Count;
                vertices.Add(edge.A);
                vertices.Add(edge.B);
                indices.Add(baseIndex);
                indices.Add(baseIndex + 1);
            }

            return new Tuple<Float3[], int[]>(vertices.ToArray(), indices.ToArray());
        }

        private static void AddFeatureTriangles(
            Float3[] vertices,
            Float3[] normals,
            int[] triangles,
            Dictionary<FeatureEdgeKey, FeatureEdgeInfo> edges)
        {
            if (vertices == null || triangles == null)
            {
                return;
            }

            for (var i = 0; i + 2 < triangles.Length; i += 3)
            {
                var ai = triangles[i];
                var bi = triangles[i + 1];
                var ci = triangles[i + 2];
                if (ai < 0 || bi < 0 || ci < 0 ||
                    ai >= vertices.Length || bi >= vertices.Length || ci >= vertices.Length)
                {
                    continue;
                }

                var a = vertices[ai];
                var b = vertices[bi];
                var c = vertices[ci];
                var ab = new Vector3(b.X - a.X, b.Y - a.Y, b.Z - a.Z);
                var ac = new Vector3(c.X - a.X, c.Y - a.Y, c.Z - a.Z);
                var normal = Vector3.Cross(ab, ac);
                if (normal.sqrMagnitude < 1e-12f)
                {
                    continue;
                }
                normal.Normalize();

                AddFeatureEdge(
                    a,
                    b,
                    normal,
                    GetFeatureEdgeShadingNormal(normals, ai, bi, normal),
                    edges);
                AddFeatureEdge(
                    b,
                    c,
                    normal,
                    GetFeatureEdgeShadingNormal(normals, bi, ci, normal),
                    edges);
                AddFeatureEdge(
                    c,
                    a,
                    normal,
                    GetFeatureEdgeShadingNormal(normals, ci, ai, normal),
                    edges);
            }
        }

        private static Vector3 GetFeatureEdgeShadingNormal(
            Float3[] normals,
            int aIndex,
            int bIndex,
            Vector3 fallback)
        {
            if (normals == null ||
                aIndex < 0 ||
                bIndex < 0 ||
                aIndex >= normals.Length ||
                bIndex >= normals.Length)
            {
                return fallback;
            }

            var a = normals[aIndex];
            var b = normals[bIndex];
            var result = new Vector3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
            if (result.sqrMagnitude < 1e-12f)
            {
                return fallback;
            }

            result.Normalize();
            return result;
        }

        private static void AddFeatureEdge(
            Float3 a,
            Float3 b,
            Vector3 faceNormal,
            Vector3 shadingNormal,
            Dictionary<FeatureEdgeKey, FeatureEdgeInfo> edges)
        {
            var key = new FeatureEdgeKey(a, b);
            FeatureEdgeInfo edge;
            if (!edges.TryGetValue(key, out edge))
            {
                edges.Add(key, new FeatureEdgeInfo(a, b, faceNormal, shadingNormal));
                return;
            }

            edge.FaceCount++;
            // Absolute dot makes the test independent of inconsistent OBJ winding.
            edge.IsSharp |= Math.Abs(Vector3.Dot(edge.FirstNormal, faceNormal)) <
                            FeatureEdgeSharpDotThreshold ||
                            Math.Abs(Vector3.Dot(edge.FirstShadingNormal, shadingNormal)) <
                            FeatureEdgeNormalSplitDotThreshold;
        }

        private static int CompareFeatureVertexKeys(FeatureVertexKey a, FeatureVertexKey b)
        {
            if (a.X != b.X) return a.X < b.X ? -1 : 1;
            if (a.Y != b.Y) return a.Y < b.Y ? -1 : 1;
            if (a.Z != b.Z) return a.Z < b.Z ? -1 : 1;
            return 0;
        }

        private static Tuple<Float3[], int[]> BuildSliceOutlineData(ReferenceMeshData sourceMesh, ReferenceModel model)
        {
            if (sourceMesh == null || sourceMesh.Vertices == null || sourceMesh.Triangles == null || sourceMesh.Triangles.Length < 3)
            {
                return new Tuple<Float3[], int[]>(new Float3[0], new int[0]);
            }

            if (model.SliceMode == ReferenceSliceMode.All)
            {
                return new Tuple<Float3[], int[]>(new Float3[0], new int[0]);
            }

            var plane1Normal = RotateVector(new Float3(1f, 0f, 0f), model.SlicePlane1RotationEuler);
            var plane2Normal = RotateVector(new Float3(1f, 0f, 0f), model.SlicePlane2RotationEuler);
            var plane1Point = model.SlicePlane1Position;
            var plane2Point = model.SlicePlane2Position;

            var lineVertices = new List<Float3>();
            var lineIndices = new List<int>();
            var triangles = sourceMesh.Triangles;
            var vertices = sourceMesh.Vertices;
            for (var i = 0; i + 2 < triangles.Length; i += 3)
            {
                var a = vertices[triangles[i]];
                var b = vertices[triangles[i + 1]];
                var c = vertices[triangles[i + 2]];

                AddPlaneIntersectionSegment(a, b, c, plane1Point, plane1Normal, lineVertices, lineIndices);
                if (model.SliceMode == ReferenceSliceMode.Between)
                {
                    AddPlaneIntersectionSegment(a, b, c, plane2Point, plane2Normal, lineVertices, lineIndices);
                }

                if ((lineIndices.Count / 2) >= RealtimeSliceMaxOutlineSegments)
                {
                    break;
                }
            }

            return new Tuple<Float3[], int[]>(lineVertices.ToArray(), lineIndices.ToArray());
        }

        private static void AddPlaneIntersectionSegment(
            Float3 a,
            Float3 b,
            Float3 c,
            Float3 planePoint,
            Float3 planeNormal,
            List<Float3> lineVertices,
            List<int> lineIndices)
        {
            var da = Dot(Subtract(a, planePoint), planeNormal);
            var db = Dot(Subtract(b, planePoint), planeNormal);
            var dc = Dot(Subtract(c, planePoint), planeNormal);

            var points = new List<Float3>(2);
            TryAddEdgeIntersection(a, b, da, db, points);
            TryAddEdgeIntersection(b, c, db, dc, points);
            TryAddEdgeIntersection(c, a, dc, da, points);

            if (points.Count < 2)
            {
                return;
            }

            if (points.Count > 2)
            {
                var unique = new List<Float3>(2);
                AddUniquePoint(unique, points[0]);
                AddUniquePoint(unique, points[1]);
                AddUniquePoint(unique, points[2]);
                points = unique;
                if (points.Count < 2)
                {
                    return;
                }
            }

            lineVertices.Add(points[0]);
            lineIndices.Add(lineVertices.Count - 1);
            lineVertices.Add(points[1]);
            lineIndices.Add(lineVertices.Count - 1);
        }

        private static void TryAddEdgeIntersection(Float3 a, Float3 b, float da, float db, List<Float3> points)
        {
            var aOn = Math.Abs(da) <= SliceEpsilon;
            var bOn = Math.Abs(db) <= SliceEpsilon;

            if (aOn && bOn)
            {
                AddUniquePoint(points, a);
                AddUniquePoint(points, b);
                return;
            }

            if (aOn)
            {
                AddUniquePoint(points, a);
                return;
            }

            if (bOn)
            {
                AddUniquePoint(points, b);
                return;
            }

            if ((da > 0f && db > 0f) || (da < 0f && db < 0f))
            {
                return;
            }

            AddUniquePoint(points, Interpolate(a, b, da, db));
        }

        private static void AddUniquePoint(List<Float3> points, Float3 point)
        {
            for (var i = 0; i < points.Count; i++)
            {
                if (SquaredDistance(points[i], point) <= (SliceEpsilon * SliceEpsilon))
                {
                    return;
                }
            }

            points.Add(point);
        }

        private static float SquaredDistance(Float3 a, Float3 b)
        {
            var dx = a.X - b.X;
            var dy = a.Y - b.Y;
            var dz = a.Z - b.Z;
            return dx * dx + dy * dy + dz * dz;
        }

        private struct SliceVertex
        {
            public Float3 Position;
            public Float2 UV;
            public Float3 Normal;
        }

        private static ReferenceMeshData BuildSlicedMesh(ReferenceModel model, ReferenceMeshData sourceMesh)
        {
            var source = sourceMesh ?? model.Mesh;
            if (source == null || source.Triangles == null || source.Triangles.Length < 3 || model.SliceMode == ReferenceSliceMode.All)
            {
                return source ?? new ReferenceMeshData(new Float3[0], new int[0]);
            }

            var resultVertices = new List<Float3>(source.Triangles.Length);
            var resultUVs = source.HasUVs ? new List<Float2>(source.Triangles.Length) : null;
            var resultNormals = source.HasNormals ? new List<Float3>(source.Triangles.Length) : null;
            var resultTriangles = new List<int>(source.Triangles.Length);
            ReferenceSubmeshData[] resultSubmeshes = null;

            if (source.HasSubmeshes)
            {
                resultSubmeshes = new ReferenceSubmeshData[source.Submeshes.Length];
                for (var submeshIndex = 0; submeshIndex < source.Submeshes.Length; submeshIndex++)
                {
                    var materialTriangles = new List<int>(source.Submeshes[submeshIndex].Triangles.Length);
                    SliceTriangleSet(
                        model,
                        source,
                        source.Submeshes[submeshIndex].Triangles,
                        resultVertices,
                        resultUVs,
                        resultNormals,
                        resultTriangles,
                        materialTriangles);
                    resultSubmeshes[submeshIndex] = new ReferenceSubmeshData(
                        source.Submeshes[submeshIndex].MaterialName,
                        materialTriangles.ToArray(),
                        source.Submeshes[submeshIndex].ComponentNames,
                        source.Submeshes[submeshIndex].DiffuseTextureOverridePath);
                }
            }
            else
            {
                SliceTriangleSet(
                    model,
                    source,
                    source.Triangles,
                    resultVertices,
                    resultUVs,
                    resultNormals,
                    resultTriangles,
                    null);
            }

            return new ReferenceMeshData(
                resultVertices.ToArray(),
                resultTriangles.ToArray(),
                resultUVs != null ? resultUVs.ToArray() : null,
                resultNormals != null ? resultNormals.ToArray() : null,
                resultSubmeshes);
        }

        private static void SliceTriangleSet(
            ReferenceModel model,
            ReferenceMeshData source,
            int[] sourceTriangles,
            IList<Float3> resultVertices,
            IList<Float2> resultUVs,
            IList<Float3> resultNormals,
            IList<int> resultTriangles,
            IList<int> materialTriangles)
        {
            var n1 = RotateVector(new Float3(1f, 0f, 0f), model.SlicePlane1RotationEuler);
            var p1 = model.SlicePlane1Position;
            var n2 = RotateVector(new Float3(1f, 0f, 0f), model.SlicePlane2RotationEuler);
            var p2 = model.SlicePlane2Position;

            for (var i = 0; i + 2 < sourceTriangles.Length; i += 3)
            {
                var v1 = ReadSliceVertex(source, sourceTriangles[i]);
                var v2 = ReadSliceVertex(source, sourceTriangles[i + 1]);
                var v3 = ReadSliceVertex(source, sourceTriangles[i + 2]);

                if (model.SliceMode == ReferenceSliceMode.OneSide)
                {
                    var d1 = SignedDistance(v1.Position, p1, n1);
                    var d2 = SignedDistance(v2.Position, p1, n1);
                    var d3 = SignedDistance(v3.Position, p1, n1);
                    var keepPositive = model.SliceSide == ReferenceSliceSide.Positive;
                    var inside1 = keepPositive ? d1 >= -SliceEpsilon : d1 <= SliceEpsilon;
                    var inside2 = keepPositive ? d2 >= -SliceEpsilon : d2 <= SliceEpsilon;
                    var inside3 = keepPositive ? d3 >= -SliceEpsilon : d3 <= SliceEpsilon;
                    if (inside1 && inside2 && inside3)
                    {
                        AppendSliceTriangle(
                            v1, v2, v3,
                            resultVertices, resultUVs, resultNormals, resultTriangles, materialTriangles);
                        continue;
                    }
                    if (!inside1 && !inside2 && !inside3)
                    {
                        continue;
                    }

                    var polygon = new List<SliceVertex>(3) { v1, v2, v3 };
                    polygon = ClipSlicePolygonToHalfSpace(polygon, p1, n1, keepPositive);
                    AppendSlicePolygon(
                        polygon,
                        resultVertices, resultUVs, resultNormals, resultTriangles, materialTriangles);
                    continue;
                }

                var d11 = SignedDistance(v1.Position, p1, n1);
                var d12 = SignedDistance(v2.Position, p1, n1);
                var d13 = SignedDistance(v3.Position, p1, n1);
                var d21 = SignedDistance(v1.Position, p2, n2);
                var d22 = SignedDistance(v2.Position, p2, n2);
                var d23 = SignedDistance(v3.Position, p2, n2);

                if (model.SliceSide == ReferenceSliceSide.Positive)
                {
                    var allInside = d11 >= -SliceEpsilon && d12 >= -SliceEpsilon && d13 >= -SliceEpsilon &&
                                    d21 >= -SliceEpsilon && d22 >= -SliceEpsilon && d23 >= -SliceEpsilon;
                    if (allInside)
                    {
                        AppendSliceTriangle(
                            v1, v2, v3,
                            resultVertices, resultUVs, resultNormals, resultTriangles, materialTriangles);
                        continue;
                    }
                    if ((d11 < -SliceEpsilon && d12 < -SliceEpsilon && d13 < -SliceEpsilon) ||
                        (d21 < -SliceEpsilon && d22 < -SliceEpsilon && d23 < -SliceEpsilon))
                    {
                        continue;
                    }

                    var polygon = new List<SliceVertex>(3) { v1, v2, v3 };
                    polygon = ClipSlicePolygonToHalfSpace(polygon, p1, n1, true);
                    polygon = ClipSlicePolygonToHalfSpace(polygon, p2, n2, true);
                    AppendSlicePolygon(
                        polygon,
                        resultVertices, resultUVs, resultNormals, resultTriangles, materialTriangles);
                    continue;
                }

                var outsidePlane1 = d11 <= SliceEpsilon && d12 <= SliceEpsilon && d13 <= SliceEpsilon;
                var outsidePlane2 = d21 <= SliceEpsilon && d22 <= SliceEpsilon && d23 <= SliceEpsilon;

                if (outsidePlane1 || outsidePlane2)
                {
                    AppendSliceTriangle(
                        v1, v2, v3,
                        resultVertices, resultUVs, resultNormals, resultTriangles, materialTriangles);
                    continue;
                }

                var sourcePolygon = new List<SliceVertex>(3) { v1, v2, v3 };
                var polygonA = ClipSlicePolygonToHalfSpace(sourcePolygon, p1, n1, false);
                var polygonB = ClipSlicePolygonToHalfSpace(sourcePolygon, p1, n1, true);
                polygonB = ClipSlicePolygonToHalfSpace(polygonB, p2, n2, false);
                AppendSlicePolygon(
                    polygonA,
                    resultVertices, resultUVs, resultNormals, resultTriangles, materialTriangles);
                AppendSlicePolygon(
                    polygonB,
                    resultVertices, resultUVs, resultNormals, resultTriangles, materialTriangles);
            }
        }

        private static SliceVertex ReadSliceVertex(ReferenceMeshData source, int index)
        {
            return new SliceVertex
            {
                Position = source.Vertices[index],
                UV = source.HasUVs ? source.UVs[index] : new Float2(0f, 0f),
                Normal = source.HasNormals ? source.Normals[index] : Float3.Zero
            };
        }

        private static float SignedDistance(Float3 vertex, Float3 planePoint, Float3 planeNormal)
        {
            return (vertex.X - planePoint.X) * planeNormal.X +
                   (vertex.Y - planePoint.Y) * planeNormal.Y +
                   (vertex.Z - planePoint.Z) * planeNormal.Z;
        }

        private static List<SliceVertex> ClipSlicePolygonToHalfSpace(
            IList<SliceVertex> polygon,
            Float3 planePoint,
            Float3 planeNormal,
            bool keepPositive)
        {
            var result = new List<SliceVertex>();
            if (polygon == null || polygon.Count == 0)
            {
                return result;
            }

            var previous = polygon[polygon.Count - 1];
            var previousDistance = Dot(Subtract(previous.Position, planePoint), planeNormal);
            var previousInside = keepPositive ? previousDistance >= -SliceEpsilon : previousDistance <= SliceEpsilon;

            for (var i = 0; i < polygon.Count; i++)
            {
                var current = polygon[i];
                var currentDistance = Dot(Subtract(current.Position, planePoint), planeNormal);
                var currentInside = keepPositive ? currentDistance >= -SliceEpsilon : currentDistance <= SliceEpsilon;

                if (currentInside)
                {
                    if (!previousInside)
                    {
                        result.Add(InterpolateSliceVertex(previous, current, previousDistance, currentDistance));
                    }

                    result.Add(current);
                }
                else if (previousInside)
                {
                    result.Add(InterpolateSliceVertex(previous, current, previousDistance, currentDistance));
                }

                previous = current;
                previousDistance = currentDistance;
                previousInside = currentInside;
            }

            return result;
        }

        private static SliceVertex InterpolateSliceVertex(
            SliceVertex a,
            SliceVertex b,
            float distanceA,
            float distanceB)
        {
            var delta = distanceA - distanceB;
            if (Math.Abs(delta) < 1e-8f)
            {
                return a;
            }

            var t = distanceA / delta;
            var normal = new Float3(
                a.Normal.X + (b.Normal.X - a.Normal.X) * t,
                a.Normal.Y + (b.Normal.Y - a.Normal.Y) * t,
                a.Normal.Z + (b.Normal.Z - a.Normal.Z) * t);
            normal = NormalizeFloat3(normal);

            return new SliceVertex
            {
                Position = new Float3(
                    a.Position.X + (b.Position.X - a.Position.X) * t,
                    a.Position.Y + (b.Position.Y - a.Position.Y) * t,
                    a.Position.Z + (b.Position.Z - a.Position.Z) * t),
                UV = new Float2(
                    a.UV.X + (b.UV.X - a.UV.X) * t,
                    a.UV.Y + (b.UV.Y - a.UV.Y) * t),
                Normal = normal
            };
        }

        private static Float3 NormalizeFloat3(Float3 value)
        {
            var lengthSquared = value.X * value.X + value.Y * value.Y + value.Z * value.Z;
            if (lengthSquared < 1e-12f)
            {
                return Float3.Zero;
            }

            var inverseLength = 1f / (float)Math.Sqrt(lengthSquared);
            return new Float3(
                value.X * inverseLength,
                value.Y * inverseLength,
                value.Z * inverseLength);
        }

        private static Float3 Interpolate(Float3 a, Float3 b, float distanceA, float distanceB)
        {
            var delta = distanceA - distanceB;
            if (Math.Abs(delta) < 1e-8f)
            {
                return a;
            }

            var t = distanceA / delta;
            return new Float3(
                a.X + (b.X - a.X) * t,
                a.Y + (b.Y - a.Y) * t,
                a.Z + (b.Z - a.Z) * t);
        }

        private static void AppendSliceTriangle(
            SliceVertex a,
            SliceVertex b,
            SliceVertex c,
            IList<Float3> vertices,
            IList<Float2> uvs,
            IList<Float3> normals,
            IList<int> triangles,
            IList<int> materialTriangles)
        {
            AppendSliceVertex(a, vertices, uvs, normals, triangles, materialTriangles);
            AppendSliceVertex(b, vertices, uvs, normals, triangles, materialTriangles);
            AppendSliceVertex(c, vertices, uvs, normals, triangles, materialTriangles);
        }

        private static void AppendSliceVertex(
            SliceVertex vertex,
            IList<Float3> vertices,
            IList<Float2> uvs,
            IList<Float3> normals,
            IList<int> triangles,
            IList<int> materialTriangles)
        {
            vertices.Add(vertex.Position);
            if (uvs != null) uvs.Add(vertex.UV);
            if (normals != null) normals.Add(vertex.Normal);
            var index = vertices.Count - 1;
            triangles.Add(index);
            if (materialTriangles != null) materialTriangles.Add(index);
        }

        private static void AppendSlicePolygon(
            IList<SliceVertex> polygon,
            IList<Float3> vertices,
            IList<Float2> uvs,
            IList<Float3> normals,
            IList<int> triangles,
            IList<int> materialTriangles)
        {
            if (polygon == null || polygon.Count < 3)
            {
                return;
            }

            var baseIndex = vertices.Count;
            for (var i = 0; i < polygon.Count; i++)
            {
                vertices.Add(polygon[i].Position);
                if (uvs != null) uvs.Add(polygon[i].UV);
                if (normals != null) normals.Add(polygon[i].Normal);
            }

            for (var i = 1; i + 1 < polygon.Count; i++)
            {
                triangles.Add(baseIndex);
                triangles.Add(baseIndex + i);
                triangles.Add(baseIndex + i + 1);
                if (materialTriangles != null)
                {
                    materialTriangles.Add(baseIndex);
                    materialTriangles.Add(baseIndex + i);
                    materialTriangles.Add(baseIndex + i + 1);
                }
            }
        }

        private static Float3 RotateVector(Float3 v, Float3 euler)
        {
            var rx = euler.X * Math.PI / 180.0;
            var ry = euler.Y * Math.PI / 180.0;
            var rz = euler.Z * Math.PI / 180.0;

            var x1 = v.X;
            var y1 = (float)(v.Y * Math.Cos(rx) - v.Z * Math.Sin(rx));
            var z1 = (float)(v.Y * Math.Sin(rx) + v.Z * Math.Cos(rx));

            var x2 = (float)(x1 * Math.Cos(ry) + z1 * Math.Sin(ry));
            var y2 = y1;
            var z2 = (float)(-x1 * Math.Sin(ry) + z1 * Math.Cos(ry));

            var x3 = (float)(x2 * Math.Cos(rz) - y2 * Math.Sin(rz));
            var y3 = (float)(x2 * Math.Sin(rz) + y2 * Math.Cos(rz));
            var z3 = z2;

            return new Float3(x3, y3, z3);
        }

        private static Float3 Subtract(Float3 a, Float3 b)
        {
            return new Float3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        }

        private static float Dot(Float3 a, Float3 b)
        {
            return a.X * b.X + a.Y * b.Y + a.Z * b.Z;
        }

        private static int[] BuildLineIndices(int[] triangles)
        {
            if (triangles == null || triangles.Length < 3)
            {
                return new int[0];
            }

            var edges = new HashSet<long>();
            var lines = new List<int>(triangles.Length * 2);

            for (var i = 0; i + 2 < triangles.Length; i += 3)
            {
                AddEdge(triangles[i], triangles[i + 1], edges, lines);
                AddEdge(triangles[i + 1], triangles[i + 2], edges, lines);
                AddEdge(triangles[i + 2], triangles[i], edges, lines);
            }

            return lines.ToArray();
        }

        private static void AddEdge(int a, int b, HashSet<long> edges, List<int> lines)
        {
            var min = Math.Min(a, b);
            var max = Math.Max(a, b);
            var key = ((long)min << 32) | (uint)max;
            if (!edges.Add(key))
            {
                return;
            }

            lines.Add(a);
            lines.Add(b);
        }

        public void Destroy(object unityObject)
        {
            if (!IsAvailable || unityObject == null)
            {
                return;
            }

            var destroy = _unityObjectType.GetMethod("Destroy", new[] { _unityObjectType });
            if (destroy != null)
            {
                destroy.Invoke(null, new[] { unityObject });
            }
        }
    }
}
