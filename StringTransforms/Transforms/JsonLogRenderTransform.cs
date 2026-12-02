using StringTransforms.Interfaces;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace StringTransforms.Transforms
{
    /// <summary>
    /// Renders structured (Serilog-style) JSON log lines: on each line, the JSON object's
    /// <c>MessageTemplate</c> has its <c>{Name}</c> placeholders replaced with the matching
    /// values from <c>Properties</c>, and the line becomes
    /// <c>{prefix} {Timestamp} [{Level}]: {rendered message}</c>. One output row per input row.
    /// </summary>
    /// <remarks>
    /// The prefix is the text before the first <c>{</c> on a line (e.g. a line number), trimmed.
    /// An empty prefix, or a missing <c>Timestamp</c> or <c>Level</c>, is left out along with its separator.
    /// A line that holds no parsable JSON object with a string <c>MessageTemplate</c> is left unchanged.
    /// String values are inserted raw (unquoted); other values as their JSON text.
    /// Placeholders may carry Serilog decorations (<c>{@Name}</c>, <c>{$Name}</c>, <c>{Name:format}</c>,
    /// <c>{Name,10}</c>) - the decoration is dropped. A placeholder without a matching property is kept,
    /// and <c>{{</c> / <c>}}</c> render as literal braces.
    /// </remarks>
    /// <example>
    /// <c>12  {"Level":"Debug","MessageTemplate":"Hi {Name}","Properties":{"Name":"Bob"}}</c> becomes <c>12 [Debug]: Hi Bob</c>.
    /// </example>
    internal class JsonLogRenderTransform : ITransform
    {
        public string Transform(string text)
        {
            if (string.IsNullOrEmpty(text))
                return text;

            var lines = text.Split('\n');
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                var hasCarriageReturn = line.EndsWith("\r");
                if (hasCarriageReturn)
                    line = line.Substring(0, line.Length - 1);

                lines[i] = RenderLine(line) + (hasCarriageReturn ? "\r" : "");
            }

            return string.Join("\n", lines);
        }

        private static string RenderLine(string line)
        {
            var jsonStart = line.IndexOf('{');
            if (jsonStart < 0)
                return line;

            try
            {
                using (var doc = JsonDocument.Parse(line.Substring(jsonStart)))
                {
                    var root = doc.RootElement;
                    if (root.ValueKind != JsonValueKind.Object
                        || !root.TryGetProperty("MessageTemplate", out var template)
                        || template.ValueKind != JsonValueKind.String)
                    {
                        return line;
                    }

                    root.TryGetProperty("Properties", out var properties);
                    var parts = new List<string> { line.Substring(0, jsonStart).Trim() };
                    if (TryGetString(root, "Timestamp", out var timestamp))
                        parts.Add(timestamp);
                    if (TryGetString(root, "Level", out var level))
                        parts.Add($"[{level}]:");
                    parts.Add(Render(template.GetString(), properties));
                    return string.Join(" ", parts.Where(part => part.Length > 0));
                }
            }
            catch (JsonException)
            {
                return line;
            }
        }

        private static string Render(string template, JsonElement properties)
        {
            var result = new StringBuilder(template.Length);
            var i = 0;
            while (i < template.Length)
            {
                var c = template[i];
                if ((c == '{' || c == '}') && i + 1 < template.Length && template[i + 1] == c)
                {
                    result.Append(c);
                    i += 2;
                    continue;
                }

                var close = c == '{' ? template.IndexOf('}', i + 1) : -1;
                if (close < 0)
                {
                    result.Append(c);
                    i++;
                    continue;
                }

                var token = template.Substring(i, close - i + 1);
                result.Append(TryGetValue(properties, PropertyName(token), out var value) ? value : token);
                i = close + 1;
            }

            return result.ToString();
        }

        /// <summary>Strips the braces and any Serilog decoration (<c>@</c>/<c>$</c>, <c>,alignment</c>, <c>:format</c>).</summary>
        private static string PropertyName(string token)
        {
            var name = token.Substring(1, token.Length - 2).TrimStart('@', '$');
            var end = name.IndexOfAny(new[] { ',', ':' });
            return end < 0 ? name : name.Substring(0, end);
        }

        private static bool TryGetString(JsonElement root, string name, out string value)
        {
            value = root.TryGetProperty(name, out var property) && property.ValueKind == JsonValueKind.String
                ? property.GetString()
                : null;
            return !string.IsNullOrEmpty(value);
        }

        private static bool TryGetValue(JsonElement properties, string name, out string value)
        {
            value = null;
            if (properties.ValueKind != JsonValueKind.Object || !properties.TryGetProperty(name, out var property))
                return false;

            value = property.ValueKind == JsonValueKind.String ? property.GetString() : property.GetRawText();
            return true;
        }

        public override string ToString() => "Render JSON log message templates, one row per line";
    }
}
