using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using RbrSetup.Core.Library;
using RbrSetup.Core.Setup;
using RbrSetup.Core.Simple;

namespace RbrSetup.Core.Agent
{
    /// <summary>One change the model proposes, already checked and clamped. Values are in display units.</summary>
    public sealed class ProposedChange
    {
        internal ProposedChange(SimpleControl control, double current, double proposed, double requested, string reason)
        {
            Control = control;
            Current = current;
            Proposed = proposed;
            Requested = requested;
            Reason = reason ?? "";
        }

        public SimpleControl Control { get; }
        public double Current { get; }

        /// <summary>The value that will be applied: the requested one, clamped to the control's range and step.</summary>
        public double Proposed { get; }

        /// <summary>What the model asked for, before clamping.</summary>
        public double Requested { get; }

        public string Reason { get; }

        public bool WasClamped => Math.Abs(Requested - Proposed) > 1e-9;
    }

    /// <summary>The model's answer, ready to review.</summary>
    public sealed class AgentProposal
    {
        internal AgentProposal(string summary, IReadOnlyList<ProposedChange> changes, IReadOnlyList<string> warnings)
        {
            Summary = summary ?? "";
            Changes = changes;
            Warnings = warnings;
        }

        public string Summary { get; }
        public IReadOnlyList<ProposedChange> Changes { get; }

        /// <summary>Things that were ignored or adjusted (unknown setting, value out of range...).</summary>
        public IReadOnlyList<string> Warnings { get; }
    }

    /// <summary>
    /// Turns a driver's request into a prompt for a language model, and the model's JSON reply into a
    /// checked list of changes. The model may only use the Simple mode controls (one per axle, with
    /// clear names and ranges), so it can't touch anything else in the file.
    /// </summary>
    public static class SetupAgent
    {
        /// <summary>The system message: role, rules, reply format, and the current values of every available control.</summary>
        public static string BuildSystemPrompt(CarSetup setup, string fileName, RsfSelection selection = null)
        {
            if (setup == null) throw new ArgumentNullException(nameof(setup));

            var sb = new StringBuilder();
            sb.AppendLine("You are an experienced rally car setup engineer for the PC game Richard Burns Rally.");
            sb.AppendLine("The driver tells you how the car behaves or what they want; you change the setup to help.");
            sb.AppendLine();
            sb.AppendLine("Rules:");
            sb.AppendLine("- Only change the settings in the table below, referring to them by their id.");
            sb.AppendLine("- Keep every value between its min and max. Use sensible steps; change only what is needed (usually 1 to 6 settings).");
            sb.AppendLine("- Each setting applies to both wheels of its axle.");
            sb.AppendLine("- Camber: negative leans the top of the wheels inward. Brake bias is the % of brake pressure at the front.");
            sb.AppendLine("- Damping sets slow bump; rebound and fast bump follow it in the same proportion.");
            sb.AppendLine("- If the request is unclear, or nothing should change, return an empty changes list and say why in the summary.");
            sb.AppendLine();
            sb.AppendLine("Reply with JSON only, exactly in this form:");
            sb.AppendLine("{\"summary\": \"one or two sentences explaining the idea\", " +
                          "\"changes\": [{\"id\": \"front-springs\", \"value\": 55, \"reason\": \"short reason\"}]}");
            sb.AppendLine();
            string context = DescribeSelection(selection);
            if (context.Length > 0)
            {
                sb.AppendLine("The driver currently has this selected in the game (use it to judge surface and stage character):");
                sb.Append(context);
                sb.AppendLine();
            }
            sb.AppendLine("Current setup" + (string.IsNullOrEmpty(fileName) ? ":" : $" ({fileName}):"));
            sb.AppendLine("id | name | current | unit | min | max | step | notes");

            foreach (var control in SimpleCatalog.All.Where(c => c.IsAvailable(setup)))
            {
                double? value = control.GetDisplay(setup);
                sb.Append(control.Id).Append(" | ")
                  .Append(control.Name).Append(" | ")
                  .Append(value.HasValue ? Format(value.Value) : "?").Append(" | ")
                  .Append(control.Unit.Length > 0 ? control.Unit : "-").Append(" | ")
                  .Append(Format(control.Min)).Append(" | ")
                  .Append(Format(control.Max)).Append(" | ")
                  .Append(Format(control.Step)).Append(" | ")
                  .AppendLine(control.Notes);
            }
            return sb.ToString();
        }

        /// <summary>
        /// The full conversation for one request: a fresh system prompt with the current values, the
        /// earlier exchanges (so "a bit more" works), and the new request.
        /// </summary>
        public static IReadOnlyList<ChatMessage> BuildMessages(CarSetup setup, string fileName,
                                                               IEnumerable<ChatMessage> history, string request,
                                                               RsfSelection selection = null)
        {
            var messages = new List<ChatMessage> { ChatMessage.FromSystem(BuildSystemPrompt(setup, fileName, selection)) };
            if (history != null) messages.AddRange(history);
            messages.Add(ChatMessage.FromUser(request ?? ""));
            return messages;
        }

        /// <summary>
        /// Reads the model's reply. Tolerates code fences and text around the JSON, ids written as
        /// names, and numbers written as strings. Unknown settings, missing values and values that
        /// wouldn't change anything are left out and reported in Warnings.
        /// </summary>
        /// <exception cref="FormatException">The reply has no usable JSON object.</exception>
        public static AgentProposal ParseReply(string reply, CarSetup setup)
        {
            if (setup == null) throw new ArgumentNullException(nameof(setup));

            var root = ExtractObject(reply);
            string summary = root.TryGetValue("summary", out object s) ? s as string : null;
            var warnings = new List<string>();
            var byControl = new Dictionary<SimpleControl, ProposedChange>();

            var items = root.TryGetValue("changes", out object c) ? c as List<object> : null;
            if (items == null && c != null) warnings.Add("The reply's \"changes\" was not a list, so it was ignored.");

            foreach (var item in items ?? new List<object>())
            {
                if (!(item is Dictionary<string, object> change))
                {
                    warnings.Add("Ignored a change that was not an object.");
                    continue;
                }

                string id = (Field(change, "id") ?? Field(change, "setting") ?? Field(change, "name")) as string;
                var control = FindControl(id);
                if (control == null)
                {
                    warnings.Add($"Ignored \"{id}\": not a setting this assistant may change.");
                    continue;
                }
                if (!control.IsAvailable(setup))
                {
                    warnings.Add($"Ignored {control.Name}: this setup file doesn't have it.");
                    continue;
                }
                if (!TryGetNumber(Field(change, "value"), out double requested))
                {
                    warnings.Add($"Ignored {control.Name}: no number given.");
                    continue;
                }

                double current = control.GetDisplay(setup) ?? 0;
                double proposed = Snap(control, requested);
                if (Math.Abs(proposed - current) < control.Step / 2)
                {
                    warnings.Add($"{control.Name} is already {Format(current)} {control.Unit}; nothing to change.".Replace("  ", " "));
                    continue;
                }
                if (byControl.ContainsKey(control)) warnings.Add($"{control.Name} was changed twice; the last value is used.");

                var proposedChange = new ProposedChange(control, current, proposed, requested, Field(change, "reason") as string);
                if (requested < control.Min || requested > control.Max)
                    warnings.Add($"{control.Name}: {Format(requested)} is outside {Format(control.Min)}–{Format(control.Max)}, " +
                                 $"so {Format(proposed)} is proposed.");
                byControl[control] = proposedChange;
            }

            // Show changes in the usual control order, whatever order the model used.
            var changes = SimpleCatalog.All.Where(byControl.ContainsKey).Select(k => byControl[k]).ToList();
            return new AgentProposal(summary, changes, warnings);
        }

        // ------------------------------------------------------------------ helpers

        private static string DescribeSelection(RsfSelection selection)
        {
            if (selection == null) return "";
            var sb = new StringBuilder();
            if (selection.HasCar)
                sb.AppendLine("- Car: " + (selection.CarName ?? "car #" + selection.CarId));
            if (selection.HasStage)
            {
                string stage = selection.StageName ?? "stage #" + selection.StageId;
                if (!string.IsNullOrEmpty(selection.StageSurfaceText)) stage += " (" + selection.StageSurfaceText.ToLowerInvariant() + ")";
                sb.AppendLine("- Stage: " + stage);
            }
            return sb.ToString();
        }

        /// <summary>Finds the outermost {...} in the reply, so code fences or chatter around it don't matter.</summary>
        private static Dictionary<string, object> ExtractObject(string reply)
        {
            if (string.IsNullOrWhiteSpace(reply)) throw new FormatException("The model's reply was empty.");

            int start = reply.IndexOf('{');
            int end = reply.LastIndexOf('}');
            if (start < 0 || end <= start) throw new FormatException("The model's reply had no JSON in it.");

            if (MiniJson.Parse(reply.Substring(start, end - start + 1)) is Dictionary<string, object> root) return root;
            throw new FormatException("The model's reply was not a JSON object.");
        }

        private static object Field(Dictionary<string, object> obj, string key)
        {
            foreach (var pair in obj)
                if (string.Equals(pair.Key, key, StringComparison.OrdinalIgnoreCase)) return pair.Value;
            return null;
        }

        /// <summary>By id ("front-springs"), or by name ("Front springs") as small models sometimes do.</summary>
        private static SimpleControl FindControl(string idOrName)
        {
            if (string.IsNullOrWhiteSpace(idOrName)) return null;
            string key = idOrName.Trim();
            return SimpleCatalog.All.FirstOrDefault(c => string.Equals(c.Id, key, StringComparison.OrdinalIgnoreCase))
                   ?? SimpleCatalog.All.FirstOrDefault(c => string.Equals(c.Name, key, StringComparison.OrdinalIgnoreCase))
                   ?? SimpleCatalog.All.FirstOrDefault(c => string.Equals(c.Id, key.Replace('_', '-').Replace(' ', '-'), StringComparison.OrdinalIgnoreCase));
        }

        private static bool TryGetNumber(object value, out double number)
        {
            switch (value)
            {
                case double d:
                    number = d;
                    return !double.IsNaN(d) && !double.IsInfinity(d);
                case string text:
                    // "55", "55 N/mm" or "2,1": take the leading number, accept a decimal comma.
                    string digits = new string(text.Trim().Replace(',', '.').TakeWhile(ch => char.IsDigit(ch) || ch == '.' || ch == '-' || ch == '+').ToArray());
                    return double.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out number);
                default:
                    number = 0;
                    return false;
            }
        }

        /// <summary>Clamps to the range and rounds to the control's step.</summary>
        private static double Snap(SimpleControl control, double value)
        {
            double clamped = Math.Min(control.Max, Math.Max(control.Min, value));
            double stepped = control.Step > 0 ? Math.Round(clamped / control.Step) * control.Step : clamped;
            if (control.IsInteger) stepped = Math.Round(stepped);
            return Math.Round(Math.Min(control.Max, Math.Max(control.Min, stepped)), 6);
        }

        private static string Format(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);
    }
}
