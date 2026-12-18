using System;
using System.IO;
using System.Text.Json;

namespace Veldrid.SPIRV
{
    /// <summary>
    /// Contains information about the vertex attributes and resource types, and their binding slots, for a compiled
    /// set of shaders. This information can be used to construct <see cref="ResourceLayout"/> and
    /// <see cref="Pipeline"/> objects.
    /// </summary>
    public class SpirvReflection
    {
        /// <summary>
        /// An array containing a description of each vertex element that is used by the compiled shader set.
        /// This array will be empty for compute shaders.
        /// </summary>
        public VertexElementDescription[] VertexElements { get; }

        /// <summary>
        /// An array containing a description of each set of resources used by the compiled shader set.
        /// </summary>
        public ResourceLayoutDescription[] ResourceLayouts { get; }

        /// <summary>
        /// Constructs a new <see cref="SpirvReflection"/> instance.
        /// </summary>
        /// <param name="vertexElements">An array containing a description of each vertex element that is used by
        /// the compiled shader set.</param>
        /// <param name="resourceLayouts">An array containing a description of each set of resources used by the
        /// compiled shader set.</param>
        public SpirvReflection(
            VertexElementDescription[] vertexElements,
            ResourceLayoutDescription[] resourceLayouts)
        {
            VertexElements = vertexElements;
            ResourceLayouts = resourceLayouts;
        }

        /// <summary>
        /// Loads a <see cref="SpirvReflection"/> object from a serialized JSON file at the given path.
        /// </summary>
        /// <param name="jsonPath">The path to the JSON file.</param>
        /// <returns>A new <see cref="SpirvReflection"/> object, deserialized from the file.</returns>
        public static SpirvReflection LoadFromJson(string jsonPath)
        {
            using FileStream jsonStream = File.OpenRead(jsonPath);
            return LoadFromJson(jsonStream);
        }

        /// <summary>
        /// Loads a <see cref="SpirvReflection"/> object from a serialized JSON stream.
        /// </summary>
        /// <param name="jsonStream">The stream of serialized JSON text.</param>
        /// <returns>A new <see cref="SpirvReflection"/> object, deserialized from the stream.</returns>
        public static SpirvReflection LoadFromJson(Stream jsonStream)
        {
            using JsonDocument document = JsonDocument.Parse(jsonStream);
            JsonElement root = document.RootElement;
            return new SpirvReflection(
                ReadVertexElements(root),
                ReadResourceLayouts(root));
        }

        private static VertexElementDescription[] ReadVertexElements(JsonElement root)
        {
            if (!TryGetProperty(root, "VertexElements", out JsonElement elementsElement)
                || elementsElement.ValueKind != JsonValueKind.Array)
            {
                return Array.Empty<VertexElementDescription>();
            }

            VertexElementDescription[] elements = new VertexElementDescription[elementsElement.GetArrayLength()];
            int index = 0;
            foreach (JsonElement element in elementsElement.EnumerateArray())
            {
                elements[index++] = new VertexElementDescription(
                    ReadString(element, "Name"),
                    ReadEnum<VertexElementSemantic>(element, "Semantic"),
                    ReadEnum<VertexElementFormat>(element, "Format"),
                    ReadUInt32(element, "Offset"));
            }
            return elements;
        }

        private static ResourceLayoutDescription[] ReadResourceLayouts(JsonElement root)
        {
            if (!TryGetProperty(root, "ResourceLayouts", out JsonElement layoutsElement)
                || layoutsElement.ValueKind != JsonValueKind.Array)
            {
                return Array.Empty<ResourceLayoutDescription>();
            }

            ResourceLayoutDescription[] layouts = new ResourceLayoutDescription[layoutsElement.GetArrayLength()];
            int layoutIndex = 0;
            foreach (JsonElement layoutElement in layoutsElement.EnumerateArray())
            {
                ResourceLayoutElementDescription[] elements = ReadResourceElements(layoutElement);
                layouts[layoutIndex++] = new ResourceLayoutDescription(elements);
            }
            return layouts;
        }

        private static ResourceLayoutElementDescription[] ReadResourceElements(JsonElement layoutElement)
        {
            if (!TryGetProperty(layoutElement, "Elements", out JsonElement elementsElement)
                || elementsElement.ValueKind != JsonValueKind.Array)
            {
                return Array.Empty<ResourceLayoutElementDescription>();
            }

            ResourceLayoutElementDescription[] elements = new ResourceLayoutElementDescription[elementsElement.GetArrayLength()];
            int index = 0;
            foreach (JsonElement element in elementsElement.EnumerateArray())
            {
                elements[index++] = new ResourceLayoutElementDescription(
                    ReadString(element, "Name"),
                    ReadEnum<ResourceKind>(element, "Kind"),
                    ReadEnum<ShaderStages>(element, "Stages"),
                    TryGetProperty(element, "Options", out JsonElement optionsElement)
                        ? ParseEnum<ResourceLayoutElementOptions>(optionsElement)
                        : ResourceLayoutElementOptions.None);
            }
            return elements;
        }

        private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
        {
            if (element.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty property in element.EnumerateObject())
                {
                    if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                    {
                        value = property.Value;
                        return true;
                    }
                }
            }

            value = default;
            return false;
        }

        private static string ReadString(JsonElement element, string name)
        {
            return TryGetProperty(element, name, out JsonElement value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }

        private static uint ReadUInt32(JsonElement element, string name)
        {
            if (!TryGetProperty(element, name, out JsonElement value))
            {
                return 0;
            }
            if (value.ValueKind == JsonValueKind.Number && value.TryGetUInt32(out uint number))
            {
                return number;
            }
            if (value.ValueKind == JsonValueKind.String && uint.TryParse(value.GetString(), out number))
            {
                return number;
            }
            throw new SpirvCompilationException($"Invalid numeric value for '{name}'.");
        }

        private static T ReadEnum<T>(JsonElement element, string name) where T : struct, Enum
        {
            if (!TryGetProperty(element, name, out JsonElement value))
            {
                return default;
            }
            return ParseEnum<T>(value);
        }

        private static T ParseEnum<T>(JsonElement value) where T : struct, Enum
        {
            if (value.ValueKind == JsonValueKind.String && Enum.TryParse(value.GetString(), true, out T parsed))
            {
                return parsed;
            }
            throw new SpirvCompilationException($"Invalid value for enum '{typeof(T).Name}'.");
        }
    }
}
