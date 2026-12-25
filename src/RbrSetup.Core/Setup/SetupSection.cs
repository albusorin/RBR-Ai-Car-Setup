using System;
using RbrSetup.Core.Parameters;

namespace RbrSetup.Core.Setup
{
    /// <summary>
    /// Base for the typed views (Springs, Brakes...). Properties return null when the file lacks
    /// the parameter; assigning null is not allowed.
    /// </summary>
    public abstract class SetupSection
    {
        protected SetupSection(CarSetup setup) => Setup = setup;

        protected CarSetup Setup { get; }

        protected double? Get(string block, string key, int index = 0) =>
            Setup.Get(ParameterCatalog.Get(block, key, index));

        protected void Set(string block, string key, double? value, int index = 0)
        {
            if (!value.HasValue) throw new ArgumentNullException(nameof(value), $"{block}.{key} cannot be set to null.");
            Setup.Set(ParameterCatalog.Get(block, key, index), value.Value);
        }
    }
}
