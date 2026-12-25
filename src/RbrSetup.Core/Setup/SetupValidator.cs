using System.Collections.Generic;
using System.Globalization;
using RbrSetup.Core.Parameters;

namespace RbrSetup.Core.Setup
{
    public enum IssueSeverity
    {
        /// <summary>Not a problem, e.g. a parameter this car's file does not have.</summary>
        Info,

        /// <summary>The value is outside the editor's range; it is kept as is until edited.</summary>
        Warning
    }

    public sealed class ValidationIssue
    {
        internal ValidationIssue(ParameterDefinition definition, IssueSeverity severity, string message)
        {
            Definition = definition;
            Severity = severity;
            Message = message;
        }

        public ParameterDefinition Definition { get; }
        public IssueSeverity Severity { get; }
        public string Message { get; }

        public override string ToString() => $"{Severity}: {Message}";
    }

    /// <summary>
    /// Checks a setup against the catalog. Loading never clamps, so out-of-range values in a file
    /// are reported here instead of being silently changed.
    /// </summary>
    public static class SetupValidator
    {
        public static IReadOnlyList<ValidationIssue> Validate(CarSetup setup)
        {
            var issues = new List<ValidationIssue>();

            foreach (var definition in ParameterCatalog.All)
            {
                double? value = setup.Get(definition);
                if (!value.HasValue)
                {
                    issues.Add(new ValidationIssue(definition, IssueSeverity.Info,
                        $"{definition.FullName} is not in this file."));
                }
                else if (!definition.IsInRange(value.Value))
                {
                    issues.Add(new ValidationIssue(definition, IssueSeverity.Warning,
                        $"{definition.FullName} is {Format(definition.ToDisplay(value.Value))} {definition.Unit.Symbol}, " +
                        $"outside {Format(definition.Min)} to {Format(definition.Max)}."));
                }
            }

            return issues;
        }

        private static string Format(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
