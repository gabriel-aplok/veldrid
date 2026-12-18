using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;

namespace Veldrid.Utilities
{
    /// <summary>
    /// A parser for Wavefront OBJ files.
    /// </summary>
    public class ObjParser
    {
        private readonly ParseContext _pc = new ParseContext();

        /// <summary>
        /// Parses an <see cref="ObjFile"/> from the given raw text lines.
        /// </summary>
        /// <param name="lines">The text lines of the OBJ file.</param>
        /// <returns>A new <see cref="ObjFile"/>.</returns>
        public ObjFile Parse(string[] lines)
        {
            foreach (string line in lines)
            {
                _pc.Process(line.AsSpan());
            }
            _pc.EndOfFileReached();

            return _pc.FinalizeFile();
        }

        /// <summary>
        /// Parses an <see cref="ObjFile"/> from the given text stream.
        /// </summary>
        /// <param name="s">The <see cref="Stream"/> to read from.</param>
        /// <returns>A new <see cref="ObjFile"/>.</returns>
        public ObjFile Parse(Stream s)
        {
            using (StreamReader sr = new StreamReader(s))
            {
                char[] buffer = new char[8192];
                char[] pending = null;
                int pendingLength = 0;
                while (true)
                {
                    int read = sr.Read(buffer, 0, buffer.Length);
                    if (read <= 0)
                    {
                        break;
                    }

                    int start = 0;
                    for (int i = 0; i < read; i++)
                    {
                        if (buffer[i] == '\n')
                        {
                            int length = i - start;
                            if (pendingLength == 0)
                            {
                                if (length > 0 && buffer[i - 1] == '\r')
                                {
                                    length--;
                                }

                                _pc.Process(buffer.AsSpan(start, length));
                            }
                            else
                            {
                                AppendPending(ref pending, ref pendingLength, buffer.AsSpan(start, length));
                                int lineLength = pendingLength;
                                if (lineLength > 0 && pending[lineLength - 1] == '\r')
                                {
                                    lineLength--;
                                }

                                _pc.Process(pending.AsSpan(0, lineLength));
                                pendingLength = 0;
                            }

                            start = i + 1;
                        }
                    }

                    if (start < read)
                    {
                        AppendPending(ref pending, ref pendingLength, buffer.AsSpan(start, read - start));
                    }
                }

                if (pendingLength > 0)
                {
                    if (pending[pendingLength - 1] == '\r')
                    {
                        pendingLength--;
                    }

                    _pc.Process(pending.AsSpan(0, pendingLength));
                }
            }

            _pc.EndOfFileReached();
            return _pc.FinalizeFile();
        }

        private static void AppendPending(ref char[] pending, ref int pendingLength, ReadOnlySpan<char> segment)
        {
            int needed = pendingLength + segment.Length;
            if (pending == null || pending.Length < needed)
            {
                int newSize = pending == null ? Math.Max(256, needed) : Math.Max(needed, pending.Length * 2);
                Array.Resize(ref pending, newSize);
            }

            segment.CopyTo(pending.AsSpan(pendingLength));
            pendingLength = needed;
        }

        private class ParseContext
        {
            private List<Vector3> _positions = new List<Vector3>();
            private List<Vector3> _normals = new List<Vector3>();
            private List<Vector2> _texCoords = new List<Vector2>();

            private List<ObjFile.MeshGroup> _groups = new List<ObjFile.MeshGroup>();

            private string _currentGroupName;
            private string _currentMaterial;
            private int _currentSmoothingGroup;
            private List<ObjFile.Face> _currentGroupFaces = new List<ObjFile.Face>();

            private int _currentLine;
            private readonly List<Range> _tokens = new List<Range>();

            private string _materialLibName;

            private ReadOnlySpan<char> GetToken(ReadOnlySpan<char> line, int index) => line[_tokens[index]];

            public void Process(ReadOnlySpan<char> line)
            {
                _currentLine++;

                _tokens.Clear();
                int tokenStart = -1;
                for (int i = 0; i <= line.Length; i++)
                {
                    if (i == line.Length || line[i] == ' ')
                    {
                        if (tokenStart >= 0)
                        {
                            _tokens.Add(new Range(tokenStart, i));
                            tokenStart = -1;
                        }
                    }
                    else if (tokenStart < 0)
                    {
                        tokenStart = i;
                    }
                }

                if (_tokens.Count == 0 || GetToken(line, 0).StartsWith("#"))
                {
                    return;
                }

                switch (GetToken(line, 0))
                {
                    case "v":
                        ExpectExactly(line, 3, "v");
                        DiscoverPosition(ParseVector3(GetToken(line, 1), GetToken(line, 2), GetToken(line, 3), line, "position data"));
                        break;
                    case "vn":
                        ExpectExactly(line, 3, "vn");
                        DiscoverNormal(ParseVector3(GetToken(line, 1), GetToken(line, 2), GetToken(line, 3), line, "normal data"));
                        break;
                    case "vt":
                        ExpectAtLeast(line, 1, "vt");
                        Vector2 texCoord = ParseVector2(GetToken(line, 1), GetToken(line, 2), line, "texture coordinate data");
                        // Flip v coordinate
                        texCoord.Y = 1f - texCoord.Y;
                        DiscoverTexCoord(texCoord);
                        break;
                    case "g":
                        ExpectAtLeast(line, 1, "g");
                        FinalizeGroup();
                        _currentGroupName = line.Slice(1).Trim().ToString();
                        break;
                    case "usemtl":
                        ExpectExactly(line, 1, "usematl");
                        if (_currentMaterial != null)
                        {
                            string nextGroupName = _currentGroupName + "_Next";
                            FinalizeGroup();
                            _currentGroupName = nextGroupName;
                        }

                        _currentMaterial = GetToken(line, 1).ToString();
                        break;
                    case "s":
                        ExpectExactly(line, 1, "s");
                        if (GetToken(line, 1).SequenceEqual("off"))
                        {
                            _currentSmoothingGroup = 0;
                        }
                        else
                        {
                            _currentSmoothingGroup = ParseInt(GetToken(line, 1), line, "smoothing group");
                        }
                        break;
                    case "f":
                        ExpectAtLeast(line, 3, "f");
                        ProcessFaceLine(line);
                        break;
                    case "mtllib":
                        ExpectExactly(line, 1, "mtllib");
                        DiscoverMaterialLib(GetToken(line, 1).ToString(), line);
                        break;
                    default:
                        throw new ObjParseException(
                            string.Format("An unsupported line-type specifier, '{0}', was used on line {1}, \"{2}\"",
                            GetToken(line, 0).ToString(),
                            _currentLine,
                            new string(line)));
                }
            }

            private void DiscoverMaterialLib(string libName, ReadOnlySpan<char> line)
            {
                if (_materialLibName != null)
                {
                    throw new ObjParseException(
                        string.Format("mtllib appeared again in the file. It should only appear once. Line {0}, \"{1}\"", _currentLine, new string(line)));
                }

                _materialLibName = libName;
            }

            private void ProcessFaceLine(ReadOnlySpan<char> line)
            {
                ObjFile.FaceVertex faceVertex0 = ParseFaceVertex(GetToken(line, 1), line);

                for (int i = 0; i < _tokens.Count - 3; i++)
                {
                    ObjFile.FaceVertex faceVertex1 = ParseFaceVertex(GetToken(line, i + 2), line);
                    ObjFile.FaceVertex faceVertex2 = ParseFaceVertex(GetToken(line, i + 3), line);

                    DiscoverFace(new ObjFile.Face(faceVertex0, faceVertex1, faceVertex2, _currentSmoothingGroup));
                }
            }

            private ObjFile.FaceVertex ParseFaceVertex(ReadOnlySpan<char> faceComponents, ReadOnlySpan<char> line)
            {
                Span<Range> parts = stackalloc Range[4];
                int partCount = 0;
                int partStart = 0;
                for (int i = 0; i <= faceComponents.Length; i++)
                {
                    if (i == faceComponents.Length || faceComponents[i] == '/')
                    {
                        if (partCount < parts.Length)
                        {
                            parts[partCount] = new Range(partStart, i);
                        }

                        partCount++;
                        partStart = i + 1;
                    }
                }

                if (partCount != 1 && partCount != 2 && partCount != 3)
                {
                    throw CreateExceptionForWrongFaceCount(partCount, line);
                }

                int pos = ParseInt(faceComponents[parts[0]], line, "the first face position index");

                int texCoord = -1;
                ReadOnlySpan<char> texCoordPart = partCount >= 2 ? faceComponents[parts[1]] : default;
                if (partCount >= 2 && !texCoordPart.IsEmpty)
                {
                    texCoord = ParseInt(texCoordPart, line, "the first face texture coordinate index");
                }

                int normal = -1;
                if (partCount == 3)
                {
                    normal = ParseInt(faceComponents[parts[2]], line, "the first face normal index");
                }

                return new ObjFile.FaceVertex() { PositionIndex = pos, NormalIndex = normal, TexCoordIndex = texCoord };
            }

            private ObjParseException CreateExceptionForWrongFaceCount(int count, ReadOnlySpan<char> line)
            {
                return new ObjParseException(
                    string.Format("Expected 1, 2, or 3 face components, but got {0}, on line {1}, \"{2}\"",
                    count,
                    _currentLine,
                    new string(line)));
            }

            public void DiscoverPosition(Vector3 position)
            {
                _positions.Add(position);
            }

            public void DiscoverNormal(Vector3 normal)
            {
                _normals.Add(normal);
            }

            public void DiscoverTexCoord(Vector2 texCoord)
            {
                _texCoords.Add(texCoord);
            }

            public void DiscoverFace(ObjFile.Face face)
            {
                _currentGroupFaces.Add(face);
            }

            public void FinalizeGroup()
            {
                if (_currentGroupName != null)
                {
                    ObjFile.Face[] faces = _currentGroupFaces.ToArray();
                    _groups.Add(new ObjFile.MeshGroup(_currentGroupName, _currentMaterial, faces));

                    _currentGroupName = null;
                    _currentMaterial = null;
                    _currentSmoothingGroup = -1;
                    _currentGroupFaces.Clear();
                }
            }

            public void EndOfFileReached()
            {
                _currentGroupName = _currentGroupName ?? "GlobalFileGroup";
                _groups.Add(new ObjFile.MeshGroup(_currentGroupName, _currentMaterial, _currentGroupFaces.ToArray()));
            }

            public ObjFile FinalizeFile()
            {
                return new ObjFile(_positions.ToArray(), _normals.ToArray(), _texCoords.ToArray(), _groups.ToArray(), _materialLibName);
            }

            private Vector3 ParseVector3(ReadOnlySpan<char> xStr, ReadOnlySpan<char> yStr, ReadOnlySpan<char> zStr, ReadOnlySpan<char> line, string location)
            {
                try
                {
                    float x = float.Parse(xStr, CultureInfo.InvariantCulture);
                    float y = float.Parse(yStr, CultureInfo.InvariantCulture);
                    float z = float.Parse(zStr, CultureInfo.InvariantCulture);

                    return new Vector3(x, y, z);
                }
                catch (FormatException fe)
                {
                    throw CreateParseException(location, line, fe);
                }
            }

            private Vector2 ParseVector2(ReadOnlySpan<char> xStr, ReadOnlySpan<char> yStr, ReadOnlySpan<char> line, string location)
            {
                try
                {
                    float x = float.Parse(xStr, CultureInfo.InvariantCulture);
                    float y = float.Parse(yStr, CultureInfo.InvariantCulture);

                    return new Vector2(x, y);
                }
                catch (FormatException fe)
                {
                    throw CreateParseException(location, line, fe);
                }
            }

            private int ParseInt(ReadOnlySpan<char> intStr, ReadOnlySpan<char> line, string location)
            {
                try
                {
                    int i = int.Parse(intStr, CultureInfo.InvariantCulture);
                    return i;
                }
                catch (FormatException fe)
                {
                    throw CreateParseException(location, line, fe);
                }
            }

            private void ExpectExactly(ReadOnlySpan<char> line, int count, string name)
            {
                if (_tokens.Count != count + 1)
                {
                    string message = string.Format(
                        "Expected exactly {0} components to a line starting with {1}, on line {2}, \"{3}\".",
                        count,
                        name,
                        _currentLine,
                        new string(line));
                    throw new ObjParseException(message);
                }
            }

            private void ExpectAtLeast(ReadOnlySpan<char> line, int count, string name)
            {
                if (_tokens.Count < count + 1)
                {
                    string message = string.Format(
                        "Expected at least {0} components to a line starting with {1}, on line {2}, \"{3}\".",
                        count,
                        name,
                        _currentLine,
                        new string(line));
                    throw new ObjParseException(message);
                }
            }

            private ObjParseException CreateParseException(string location, ReadOnlySpan<char> line, FormatException fe)
            {
                string message = string.Format("An error ocurred while parsing {0} on line {1}, \"{2}\"", location, _currentLine, new string(line));
                return new ObjParseException(message, fe);
            }
        }
    }

    /// <summary>
    /// An parsing error for Wavefront OBJ files.
    /// </summary>
    public class ObjParseException : Exception
    {
        public ObjParseException(string message) : base(message)
        {
        }

        public ObjParseException(string message, Exception innerException) : base(message, innerException)
        {
        }
    }

    /// <summary>
    /// Represents a parset Wavefront OBJ file.
    /// </summary>
    public class ObjFile
    {
        public Vector3[] Positions { get; }
        public Vector3[] Normals { get; }
        public Vector2[] TexCoords { get; }
        public MeshGroup[] MeshGroups { get; }
        public string MaterialLibName { get; }

        public ObjFile(Vector3[] positions, Vector3[] normals, Vector2[] texCoords, MeshGroup[] meshGroups, string materialLibName)
        {
            Positions = positions;
            Normals = normals;
            TexCoords = texCoords;
            MeshGroups = meshGroups;
            MaterialLibName = materialLibName;
        }

        /// <summary>
        /// Gets a <see cref="ConstructedMeshInfo"/> for the given OBJ <see cref="MeshGroup"/>.
        /// </summary>
        /// <param name="group">The OBJ <see cref="MeshGroup"/> to construct.</param>
        /// <returns>A new <see cref="ConstructedMeshInfo"/>.</returns>
        public ConstructedMeshInfo GetMesh(MeshGroup group)
        {
            Dictionary<FaceVertex, ushort> vertexMap = new Dictionary<FaceVertex, ushort>();
            ushort[] indices = new ushort[group.Faces.Length * 3];
            List<VertexPositionNormalTexture> vertices = new List<VertexPositionNormalTexture>();

            for (int i = 0; i < group.Faces.Length; i++)
            {
                Face face = group.Faces[i];
                ushort index0 = GetOrCreate(vertexMap, vertices, face.Vertex0, face.Vertex1, face.Vertex2);
                ushort index1 = GetOrCreate(vertexMap, vertices, face.Vertex1, face.Vertex2, face.Vertex0);
                ushort index2 = GetOrCreate(vertexMap, vertices, face.Vertex2, face.Vertex0, face.Vertex1);

                // Reverse winding order here.
                indices[(i * 3)] = index0;
                indices[(i * 3) + 2] = index1;
                indices[(i * 3) + 1] = index2;
            }

            return new ConstructedMeshInfo(vertices.ToArray(), indices, group.Material);
        }

        /// <summary>
        /// Constructs the first <see cref="MeshGroup"/> in this file.
        /// </summary>
        /// <returns>A new <see cref="ConstructedMeshInfo"/>.</returns>
        public ConstructedMeshInfo GetFirstMesh()
        {
            return GetMesh(MeshGroups[0]);
        }

        private ushort GetOrCreate(
            Dictionary<FaceVertex, ushort> vertexMap,
            List<VertexPositionNormalTexture> vertices,
            FaceVertex key,
            FaceVertex adjacent1,
            FaceVertex adjacent2)
        {
            ushort index;
            if (!vertexMap.TryGetValue(key, out index))
            {
                VertexPositionNormalTexture vertex = ConstructVertex(key, adjacent1, adjacent2);
                vertices.Add(vertex);
                index = checked((ushort)(vertices.Count - 1));
                vertexMap.Add(key, index);
            }

            return index;
        }

        private VertexPositionNormalTexture ConstructVertex(FaceVertex key, FaceVertex adjacent1, FaceVertex adjacent2)
        {
            Vector3 position = Positions[key.PositionIndex - 1];
            Vector3 normal;
            if (key.NormalIndex == -1)
            {
                normal = ComputeNormal(key, adjacent1, adjacent2);
            }
            else
            {
                normal = Normals[key.NormalIndex - 1];
            }


            Vector2 texCoord = key.TexCoordIndex == -1 ? Vector2.Zero : TexCoords[key.TexCoordIndex - 1];

            return new VertexPositionNormalTexture(position, normal, texCoord);
        }

        private Vector3 ComputeNormal(FaceVertex v1, FaceVertex v2, FaceVertex v3)
        {
            Vector3 pos1 = Positions[v1.PositionIndex - 1];
            Vector3 pos2 = Positions[v2.PositionIndex - 1];
            Vector3 pos3 = Positions[v3.PositionIndex - 1];

            return Vector3.Normalize(Vector3.Cross(pos1 - pos2, pos1 - pos3));
        }

        /// <summary>
        /// An OBJ file construct describing an individual mesh group.
        /// </summary>
        public struct MeshGroup
        {
            /// <summary>
            /// The name.
            /// </summary>
            public readonly string Name;

            /// <summary>
            /// The name of the associated <see cref="MaterialDefinition"/>.
            /// </summary>
            public readonly string Material;

            /// <summary>
            /// The set of <see cref="Face"/>s comprising this mesh group.
            /// </summary>
            public readonly Face[] Faces;

            /// <summary>
            /// Constructs a new <see cref="MeshGroup"/>.
            /// </summary>
            /// <param name="name">The name.</param>
            /// <param name="material">The name of the associated <see cref="MaterialDefinition"/>.</param>
            /// <param name="faces">The faces.</param>
            public MeshGroup(string name, string material, Face[] faces)
            {
                Name = name;
                Material = material;
                Faces = faces;
            }
        }

        /// <summary>
        /// An OBJ file construct describing the indices of vertex components.
        /// </summary>
        public struct FaceVertex
        {
            /// <summary>
            /// The index of the position component.
            /// </summary>
            public int PositionIndex;

            /// <summary>
            /// The index of the normal component.
            /// </summary>
            public int NormalIndex;

            /// <summary>
            /// The index of the texture coordinate component.
            /// </summary>
            public int TexCoordIndex;

            public override string ToString()
            {
                return string.Format("Pos:{0}, Normal:{1}, TexCoord:{2}", PositionIndex, NormalIndex, TexCoordIndex);
            }
        }

        /// <summary>
        /// An OBJ file construct describing an individual mesh face.
        /// </summary>
        public struct Face
        {
            /// <summary>
            /// The first vertex.
            /// </summary>
            public readonly FaceVertex Vertex0;

            /// <summary>
            /// The second vertex.
            /// </summary>
            public readonly FaceVertex Vertex1;

            /// <summary>
            /// The third vertex.
            /// </summary>
            public readonly FaceVertex Vertex2;

            /// <summary>
            /// The smoothing group. Describes which kind of vertex smoothing should be applied.
            /// </summary>
            public readonly int SmoothingGroup;

            public Face(FaceVertex v0, FaceVertex v1, FaceVertex v2, int smoothingGroup = -1)
            {
                Vertex0 = v0;
                Vertex1 = v1;
                Vertex2 = v2;

                SmoothingGroup = smoothingGroup;
            }
        }
    }

    /// <summary>
    /// A standalone <see cref="MeshData"/> created from information from an <see cref="ObjFile"/>.
    /// </summary>
    public class ConstructedMeshInfo : MeshData
    {
        /// <summary>
        /// The vertices of the mesh.
        /// </summary>
        public VertexPositionNormalTexture[] Vertices { get; }

        /// <summary>
        /// The indices of the mesh.
        /// </summary>
        public ushort[] Indices { get; }

        /// <summary>
        /// The name of the <see cref="MaterialDefinition"/> associated with this mesh.
        /// </summary>
        public string MaterialName { get; }

        /// <summary>
        /// Constructs a new <see cref="ConstructedMeshInfo"/>.
        /// </summary>
        /// <param name="vertices">The vertices.</param>
        /// <param name="indices">The indices.</param>
        /// <param name="materialName">The name of the associated MTL <see cref="MaterialDefinition"/>.</param>
        public ConstructedMeshInfo(VertexPositionNormalTexture[] vertices, ushort[] indices, string materialName)
        {
            Vertices = vertices;
            Indices = indices;
            MaterialName = materialName;
        }

        public DeviceBuffer CreateVertexBuffer(ResourceFactory factory, CommandList cl)
        {
            DeviceBuffer vb = factory.CreateBuffer(
                new BufferDescription((uint)(Vertices.Length * VertexPositionNormalTexture.SizeInBytes), BufferUsage.VertexBuffer));
            cl.UpdateBuffer(vb, 0, Vertices);
            return vb;
        }

        public DeviceBuffer CreateIndexBuffer(ResourceFactory factory, CommandList cl, out int indexCount)
        {
            DeviceBuffer ib = factory.CreateBuffer(new BufferDescription((uint)(Indices.Length * sizeof(int)), BufferUsage.IndexBuffer));
            cl.UpdateBuffer(ib, 0, Indices);
            indexCount = Indices.Length;
            return ib;
        }

        public unsafe BoundingSphere GetBoundingSphere()
        {
            fixed (VertexPositionNormalTexture* ptr = Vertices)
            {
                return BoundingSphere.CreateFromPoints((Vector3*)ptr, Vertices.Length, VertexPositionNormalTexture.SizeInBytes);
            }
        }

        public unsafe BoundingBox GetBoundingBox()
        {
            fixed (VertexPositionNormalTexture* ptr = Vertices)
            {
                return BoundingBox.CreateFromPoints(
                    (Vector3*)ptr,
                    Vertices.Length,
                    VertexPositionNormalTexture.SizeInBytes,
                    Quaternion.Identity,
                    Vector3.Zero,
                    Vector3.One);
            }
        }

        public bool RayCast(Ray ray, out float distance)
        {
            distance = float.MaxValue;
            bool result = false;
            for (int i = 0; i < Indices.Length - 2; i += 3)
            {
                Vector3 v0 = Vertices[Indices[i + 0]].Position;
                Vector3 v1 = Vertices[Indices[i + 1]].Position;
                Vector3 v2 = Vertices[Indices[i + 2]].Position;

                float newDistance;
                if (ray.Intersects(ref v0, ref v1, ref v2, out newDistance))
                {
                    if (newDistance < distance)
                    {
                        distance = newDistance;
                    }

                    result = true;
                }
            }

            return result;
        }

        public int RayCast(Ray ray, List<float> distances)
        {
            int hits = 0;
            for (int i = 0; i < Indices.Length - 2; i += 3)
            {
                Vector3 v0 = Vertices[Indices[i + 0]].Position;
                Vector3 v1 = Vertices[Indices[i + 1]].Position;
                Vector3 v2 = Vertices[Indices[i + 2]].Position;

                if (ray.Intersects(ref v0, ref v1, ref v2, out float newDistance))
                {
                    hits++;
                    distances.Add(newDistance);
                }
            }

            return hits;
        }

        public Vector3[] GetVertexPositions()
        {
            return Vertices.Select(vpnt => vpnt.Position).ToArray();
        }

        public ushort[] GetIndices()
        {
            return Indices;
        }
    }
}