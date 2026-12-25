namespace RbrSetup.Core.Parameters
{
    /// <summary>The UI tab a parameter appears on.</summary>
    public enum ParameterGroup
    {
        Front,
        Rear,
        Gearbox,
        Differential,
        Brakes,
        Tyres
    }

    /// <summary>Whether a parameter is continuous or a whole number (slot or ID).</summary>
    public enum ValueKind
    {
        Real,
        Integer
    }
}
