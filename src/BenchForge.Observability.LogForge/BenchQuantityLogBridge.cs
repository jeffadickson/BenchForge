using LogForge.Core.Units;
using LogForge.SharpUnits;
using UnitsNet;

namespace BenchForge.Observability.LogForge;

/// <summary>
/// Converts strongly typed <c>UnitsNet</c> bench measurements into canonical <c>SharpUnits</c>
/// <c>SemanticQuantityRecord</c> (<see cref="UnitQuantity"/> and <see cref="QuantitySpec"/>) representations
/// so LogForge's query engine evaluates unit-aware predicates (for example, <c>BusVoltage&gt;27500mV</c> or
/// <c>ChamberTemp&gt;70degC</c>) in coherent SI base units.
/// </summary>
public static class BenchQuantityLogBridge
{
    /// <summary>Convert an <see cref="ElectricPotential"/> to a LogForge <see cref="UnitQuantity"/> in Volts (<c>si.voltage</c>).</summary>
    /// <param name="value">Measured or setpoint electric potential.</param>
    /// <param name="displayUnit">Optional display unit hint (defaults to <c>"V"</c>).</param>
    /// <param name="standardUncertainty">Optional standard measurement uncertainty in Volts.</param>
    /// <returns>SI <see cref="UnitQuantity"/> representing <paramref name="value"/>.</returns>
    public static UnitQuantity ToUnitQuantity(ElectricPotential value, string displayUnit = "V", double? standardUncertainty = null) =>
        CreateQuantity("si.voltage", value.Volts, displayUnit, standardUncertainty, nameof(value));

    /// <summary>Convert an <see cref="ElectricCurrent"/> to a LogForge <see cref="UnitQuantity"/> in Amperes (<c>si.current</c>).</summary>
    /// <param name="value">Measured or setpoint electric current.</param>
    /// <param name="displayUnit">Optional display unit hint (defaults to <c>"A"</c>).</param>
    /// <param name="standardUncertainty">Optional standard measurement uncertainty in Amperes.</param>
    /// <returns>SI <see cref="UnitQuantity"/> representing <paramref name="value"/>.</returns>
    public static UnitQuantity ToUnitQuantity(ElectricCurrent value, string displayUnit = "A", double? standardUncertainty = null) =>
        CreateQuantity("si.current", value.Amperes, displayUnit, standardUncertainty, nameof(value));

    /// <summary>Convert an <see cref="ElectricResistance"/> to a LogForge <see cref="UnitQuantity"/> in Ohms (<c>si.resistance</c>).</summary>
    /// <param name="value">Measured or modeled electric resistance.</param>
    /// <param name="displayUnit">Optional display unit hint (defaults to <c>"Ohm"</c>).</param>
    /// <param name="standardUncertainty">Optional standard measurement uncertainty in Ohms.</param>
    /// <returns>SI <see cref="UnitQuantity"/> representing <paramref name="value"/>.</returns>
    public static UnitQuantity ToUnitQuantity(ElectricResistance value, string displayUnit = "Ohm", double? standardUncertainty = null) =>
        CreateQuantity("si.resistance", value.Ohms, displayUnit, standardUncertainty, nameof(value));

    /// <summary>Convert a <see cref="Power"/> value to a LogForge <see cref="UnitQuantity"/> in Watts (<c>si.power</c>).</summary>
    /// <param name="value">Measured or setpoint power.</param>
    /// <param name="displayUnit">Optional display unit hint (defaults to <c>"W"</c>).</param>
    /// <param name="standardUncertainty">Optional standard measurement uncertainty in Watts.</param>
    /// <returns>SI <see cref="UnitQuantity"/> representing <paramref name="value"/>.</returns>
    public static UnitQuantity ToUnitQuantity(Power value, string displayUnit = "W", double? standardUncertainty = null) =>
        CreateQuantity("si.power", (double)value.Watts, displayUnit, standardUncertainty, nameof(value));

    /// <summary>Convert a <see cref="Frequency"/> value to a LogForge <see cref="UnitQuantity"/> in Hertz (<c>si.frequency</c>).</summary>
    /// <param name="value">Measured or setpoint frequency.</param>
    /// <param name="displayUnit">Optional display unit hint (defaults to <c>"Hz"</c>).</param>
    /// <param name="standardUncertainty">Optional standard measurement uncertainty in Hertz.</param>
    /// <returns>SI <see cref="UnitQuantity"/> representing <paramref name="value"/>.</returns>
    public static UnitQuantity ToUnitQuantity(Frequency value, string displayUnit = "Hz", double? standardUncertainty = null) =>
        CreateQuantity("si.frequency", value.Hertz, displayUnit, standardUncertainty, nameof(value));

    /// <summary>
    /// Convert a <see cref="Temperature"/> value to a LogForge <see cref="UnitQuantity"/> in SI Kelvins (<c>si.temperature</c>)
    /// while preserving <paramref name="displayUnit"/> (defaults to <c>"degC"</c>) so unit-aware temperature queries convert consistently.
    /// </summary>
    /// <param name="value">Measured or setpoint temperature.</param>
    /// <param name="displayUnit">Optional display unit hint (defaults to <c>"degC"</c>).</param>
    /// <param name="standardUncertainty">Optional standard measurement uncertainty in Kelvins.</param>
    /// <returns>SI Kelvin <see cref="UnitQuantity"/> representing <paramref name="value"/>.</returns>
    public static UnitQuantity ToUnitQuantity(Temperature value, string displayUnit = "degC", double? standardUncertainty = null) =>
        CreateQuantity("si.temperature", value.Kelvins, displayUnit, standardUncertainty, nameof(value));

    /// <summary>Convert an <see cref="ElectricCapacitance"/> value to a LogForge <see cref="UnitQuantity"/> in Farads (<c>si.capacitance</c>).</summary>
    /// <param name="value">Measured or nominal capacitance.</param>
    /// <param name="displayUnit">Optional display unit hint (defaults to <c>"F"</c>).</param>
    /// <param name="standardUncertainty">Optional standard measurement uncertainty in Farads.</param>
    /// <returns>SI <see cref="UnitQuantity"/> representing <paramref name="value"/>.</returns>
    public static UnitQuantity ToUnitQuantity(ElectricCapacitance value, string displayUnit = "F", double? standardUncertainty = null) =>
        CreateQuantity("si.capacitance", value.Farads, displayUnit, standardUncertainty, nameof(value));

    /// <summary>Convert a <see cref="Duration"/> value to a LogForge <see cref="UnitQuantity"/> in Seconds (<c>si.duration</c>).</summary>
    /// <param name="value">Measured or simulated duration.</param>
    /// <param name="displayUnit">Optional display unit hint (defaults to <c>"s"</c>).</param>
    /// <param name="standardUncertainty">Optional standard measurement uncertainty in Seconds.</param>
    /// <returns>SI <see cref="UnitQuantity"/> representing <paramref name="value"/>.</returns>
    public static UnitQuantity ToUnitQuantity(Duration value, string displayUnit = "s", double? standardUncertainty = null) =>
        CreateQuantity("si.duration", value.Seconds, displayUnit, standardUncertainty, nameof(value));

    /// <summary>Convert any LogForge <see cref="UnitQuantity"/> into a <see cref="QuantitySpec"/> for <c>LogForge.SharpUnits</c>.</summary>
    /// <param name="quantity">SI unit quantity produced by <see cref="BenchQuantityLogBridge"/>.</param>
    /// <returns>Matching <see cref="QuantitySpec"/>.</returns>
    public static QuantitySpec ToQuantitySpec(UnitQuantity quantity)
    {
        ArgumentNullException.ThrowIfNull(quantity);
        return new QuantitySpec(quantity.Kind, quantity.SiValue, quantity.DisplayUnit, quantity.StandardUncertainty);
    }

    private static UnitQuantity CreateQuantity(
        string kind,
        double siValue,
        string displayUnit,
        double? standardUncertainty,
        string paramName)
    {
        if (!double.IsFinite(siValue))
            throw new ArgumentOutOfRangeException(paramName, siValue, $"Physical quantity '{kind}' must be finite.");
        if (standardUncertainty.HasValue && (!double.IsFinite(standardUncertainty.Value) || standardUncertainty.Value < 0))
            throw new ArgumentOutOfRangeException(nameof(standardUncertainty), standardUncertainty, "Standard uncertainty must be non-negative and finite.");
        ArgumentException.ThrowIfNullOrWhiteSpace(displayUnit);
        return new UnitQuantity(1, kind, siValue, displayUnit, standardUncertainty);
    }
}
