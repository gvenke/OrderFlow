using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;

namespace OrderFlow.SharedInfrastructure
{
    public static class UtilityExtensions
    {
        public static JsonElement? GetNestedProperty(this JsonElement element, string path)
        {
            JsonElement current = element;

            foreach (string segment in path.Split('.'))
            {
                if (current.ValueKind != JsonValueKind.Object ||
                    !current.TryGetProperty(segment, out current))
                {
                    return null;
                }
            }

            return current;
        }
    }
}
