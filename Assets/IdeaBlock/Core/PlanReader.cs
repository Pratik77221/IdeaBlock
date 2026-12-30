using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace IdeaBlock.Core
{
    /// <summary>
    /// Turns text into tower layers. The text can be a saved plan or a reply from Claude, and it may still be
    /// arriving, so every finished {...} is read and anything unusable is skipped.
    /// </summary>
    public static class PlanReader
    {
        /// <summary>Every usable layer so far. Reading a longer version of the same reply only ever adds to the list.</summary>
        public static List<Layer> ReadLayers(string text)
        {
            var layers = new List<Layer>();
            foreach (var o in Objects(text))
            {
                var many = o["layers"] as JArray;
                foreach (var item in many != null ? many : new JArray(o))
                {
                    var layer = ReadLayer(item as JObject);
                    if (layer != null && layers.Count < TowerRules.Layers) layers.Add(layer);
                }
            }
            return layers;
        }

        /// <summary>A complete plan, or null if there aren't ten good layers in the text.</summary>
        public static TowerPlan ReadPlan(string plan, string text)
        {
            var tower = new TowerPlan { Plan = Tidy(plan, 240), Layers = ReadLayers(text) };
            return tower.IsComplete ? tower : null;
        }

        /// <summary>Reads what <see cref="Write"/> wrote, or null.</summary>
        public static TowerPlan ReadSaved(string json)
        {
            try
            {
                string plan = Text(JObject.Parse(json), "plan", 240);
                return plan == "" ? null : ReadPlan(plan, json);
            }
            catch (JsonException) { return null; }
        }

        public static string Write(TowerPlan tower) => new JObject
        {
            ["plan"] = tower.Plan,
            ["layers"] = new JArray(tower.Layers.Select(l => new JObject
            {
                ["need"] = l.Need,
                ["blocks"] = new JArray(l.Blocks.Select(b => new JObject
                {
                    ["label"] = b.Label, ["strength"] = b.Strength, ["claim"] = b.Claim,
                    ["why"] = b.Why, ["ifWrong"] = b.IfWrong, ["test"] = b.Test,
                })),
            })),
        }.ToString(Formatting.Indented);

        public static string Tidy(string text, int max)
        {
            text = Regex.Replace(text ?? "", @"\s+", " ").Trim();
            return text.Length <= max ? text : text.Substring(0, max);
        }

        static string Text(JObject o, string key, int max) => Tidy(o[key] is JValue v ? Convert.ToString(v.Value) : "", max);

        static Layer ReadLayer(JObject o)
        {
            if (!(o?["blocks"] is JArray items)) return null;
            string need = Text(o, "need", 48);
            var blocks = items.Select(i => ReadBlock(i as JObject)).Where(b => b != null).Take(3).ToArray();
            return need != "" && blocks.Length == 3 ? new Layer { Need = need, Blocks = TowerRules.Arrange(blocks) } : null;
        }

        static Assumption ReadBlock(JObject o)
        {
            if (o == null) return null;
            string label = Text(o, "label", 24);
            var s = o["strength"];
            if (label == "" || s == null || (s.Type != JTokenType.Integer && s.Type != JTokenType.Float)) return null;
            double strength = Math.Round((double)s);
            if (!(strength >= 1 && strength <= 5)) return null;
            string claim = Text(o, "claim", 240);
            return new Assumption
            {
                Label = label, Strength = (int)strength, Claim = claim == "" ? label : claim,
                Why = Text(o, "why", 240), IfWrong = Text(o, "ifWrong", 240), Test = Text(o, "test", 240),
            };
        }

        static IEnumerable<JObject> Objects(string text)
        {
            for (int i = text.IndexOf('{'); i >= 0;)
            {
                int end = Closes(text, i);
                JObject o = null;
                if (end > 0) try { o = JObject.Parse(text.Substring(i, end - i)); } catch (JsonException) { }
                if (o != null) yield return o;
                int next = o != null ? end : i + 1;
                i = next < text.Length ? text.IndexOf('{', next) : -1;
            }
        }

        /// <summary>Where the {...} that opens at `from` ends, or 0 if it hasn't closed yet.</summary>
        static int Closes(string text, int from)
        {
            int depth = 0;
            bool quoted = false;
            for (int i = from; i < text.Length; i++)
            {
                char c = text[i];
                if (quoted) { if (c == '\\') i++; else if (c == '"') quoted = false; }
                else if (c == '"') quoted = true;
                else if (c == '{') depth++;
                else if (c == '}' && --depth == 0) return i + 1;
            }
            return 0;
        }
    }
}
