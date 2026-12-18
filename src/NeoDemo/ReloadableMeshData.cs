using System;
using System.Collections.Generic;
using System.Numerics;
using Veldrid.Utilities;

namespace Veldrid.NeoDemo;

internal sealed class ReloadableMeshData : MeshData
{
    private MeshData _meshData;
    private readonly BoundingBox _bounds;
    private readonly BoundingSphere _sphere;

    public bool HasCpuData => _meshData != null;

    public ReloadableMeshData(MeshData meshData)
    {
        _meshData = meshData ?? throw new ArgumentNullException(nameof(meshData));
        _bounds = meshData.GetBoundingBox();
        _sphere = meshData.GetBoundingSphere();
    }

    public void SetMeshData(MeshData meshData)
    {
        _meshData = meshData ?? throw new ArgumentNullException(nameof(meshData));
    }

    public void ReleaseCpuData()
    {
        _meshData = null;
    }

    public DeviceBuffer CreateVertexBuffer(ResourceFactory factory, CommandList cl)
    {
        return RequireMeshData().CreateVertexBuffer(factory, cl);
    }

    public DeviceBuffer CreateIndexBuffer(ResourceFactory factory, CommandList cl, out int indexCount)
    {
        return RequireMeshData().CreateIndexBuffer(factory, cl, out indexCount);
    }

    public BoundingSphere GetBoundingSphere() => _sphere;

    public BoundingBox GetBoundingBox() => _bounds;

    public bool RayCast(Ray ray, out float distance)
    {
        return RequireMeshData().RayCast(ray, out distance);
    }

    public int RayCast(Ray ray, List<float> distances)
    {
        return RequireMeshData().RayCast(ray, distances);
    }

    public Vector3[] GetVertexPositions()
    {
        return RequireMeshData().GetVertexPositions();
    }

    public ushort[] GetIndices()
    {
        return RequireMeshData().GetIndices();
    }

    private MeshData RequireMeshData()
    {
        if (_meshData == null)
        {
            throw new InvalidOperationException("Mesh CPU data is not loaded.");
        }

        return _meshData;
    }
}
