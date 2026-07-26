using System;

namespace Stencil
{
    public enum ReferenceModelFormat
    {
        Obj,
        Fbx,
        Dae,
        Stl,
        Unknown
    }

    public enum ReferenceDisplayMode
    {
        OuterShell,
        Mixed,
        Wireframe
    }

    public enum ReferenceSliceMode
    {
        All,
        OneSide,
        Between
    }

    public enum ReferenceSliceSide
    {
        Positive,
        Negative
    }

    public struct Float4
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;
        public readonly float W;

        public Float4(float x, float y, float z, float w)
        {
            X = x;
            Y = y;
            Z = z;
            W = w;
        }

        public static Float4 White
        {
            get { return new Float4(1f, 1f, 1f, 1f); }
        }
    }

    public struct Float2
    {
        public readonly float X;
        public readonly float Y;

        public Float2(float x, float y)
        {
            X = x;
            Y = y;
        }
    }

    public struct Float3
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public Float3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static Float3 One
        {
            get { return new Float3(1f, 1f, 1f); }
        }

        public static Float3 Zero
        {
            get { return new Float3(0f, 0f, 0f); }
        }
    }

    public sealed class ReferenceMaterialDefinition
    {
        public string Name { get; private set; }
        public Float3 DiffuseColor { get; private set; }
        public bool HasExplicitDiffuseColor { get; private set; }
        public string DiffuseTexturePath { get; private set; }
        public float Opacity { get; private set; }

        public ReferenceMaterialDefinition(string name, Float3 diffuseColor, string diffuseTexturePath)
            : this(name, diffuseColor, true, diffuseTexturePath, 1f)
        {
        }

        public ReferenceMaterialDefinition(string name, Float3 diffuseColor, string diffuseTexturePath, float opacity)
            : this(name, diffuseColor, true, diffuseTexturePath, opacity)
        {
        }

        public ReferenceMaterialDefinition(
            string name,
            Float3 diffuseColor,
            bool hasExplicitDiffuseColor,
            string diffuseTexturePath,
            float opacity)
        {
            Name = name ?? string.Empty;
            DiffuseColor = diffuseColor;
            HasExplicitDiffuseColor = hasExplicitDiffuseColor;
            DiffuseTexturePath = diffuseTexturePath;
            Opacity = opacity < 0f ? 0f : (opacity > 1f ? 1f : opacity);
        }
    }

    public sealed class ReferenceSubmeshData
    {
        public string MaterialName { get; private set; }
        public int[] Triangles { get; private set; }
        public string[] ComponentNames { get; private set; }
        public string DiffuseTextureOverridePath { get; private set; }

        public ReferenceSubmeshData(string materialName, int[] triangles)
            : this(materialName, triangles, null, null)
        {
        }

        public ReferenceSubmeshData(
            string materialName,
            int[] triangles,
            string[] componentNames,
            string diffuseTextureOverridePath)
        {
            MaterialName = materialName ?? string.Empty;
            Triangles = triangles ?? new int[0];
            ComponentNames = componentNames ?? new string[0];
            DiffuseTextureOverridePath = diffuseTextureOverridePath;
        }
    }

    public struct FloatRect
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Width;
        public readonly float Height;

        public FloatRect(float x, float y, float width, float height)
        {
            if (width <= 0f)
            {
                throw new ArgumentOutOfRangeException("width", "Width must be > 0.");
            }

            if (height <= 0f)
            {
                throw new ArgumentOutOfRangeException("height", "Height must be > 0.");
            }

            X = x;
            Y = y;
            Width = width;
            Height = height;
        }
    }
}
