using BenchForge.Flight;
using Cameo.Runtime.Interop;
using Cameo.Runtime.Vm;
using UnitsNet;

namespace BenchForge.Cameo;

/// <summary>
/// Strict, fail-closed dimensional bridge converting native <c>Cameo-script</c> / <c>SharpUnits</c>
/// (<c>SharpUnits.Quantity</c> and <c>SharpUnits.QuantityPoint</c>) values to strongly typed <c>UnitsNet</c>
/// quantities and wrapping <c>UnitsNet</c> values back into <c>SharpUnits.Quantity</c> userdata for Cameo callbacks.
/// </summary>
public static class CameoUnitBridge
{
    /// <summary>Convert a Cameo <see cref="Value"/> into an <see cref="ElectricPotential"/>, failing closed on dimensional mismatch.</summary>
    /// <param name="state">Active Cameo VM state.</param>
    /// <param name="raw">Cameo value (<c>SharpUnits.Quantity</c> voltage literal, compact string like <c>"28 V"</c>, or finite SI volts).</param>
    /// <param name="paramName">Parameter name for diagnostic error messages.</param>
    /// <returns>Typed <see cref="ElectricPotential"/>.</returns>
    public static ElectricPotential ToElectricPotential(LuaState state, Value raw, string paramName)
    {
        if (TryConvertQuantity(state, raw, "V", paramName, out double volts))
            return ElectricPotential.FromVolts(volts);
        if (raw.Kind == ValueKind.String)
            return CameoUnitConverter.ToElectricPotential(CameoQuantity.Parse(raw.ToText()));
        if (raw.TryToDouble(out double d) && double.IsFinite(d))
            return ElectricPotential.FromVolts(d);
        throw new ArgumentException($"Parameter '{paramName}' expects a Cameo voltage quantity (e.g., 28.0V or 500mV).");
    }

    /// <summary>Convert a Cameo <see cref="Value"/> into an <see cref="ElectricCurrent"/>, failing closed on dimensional mismatch.</summary>
    /// <param name="state">Active Cameo VM state.</param>
    /// <param name="raw">Cameo value (<c>SharpUnits.Quantity</c> current literal, compact string like <c>"500 mA"</c>, or finite SI amperes).</param>
    /// <param name="paramName">Parameter name for diagnostic error messages.</param>
    /// <returns>Typed <see cref="ElectricCurrent"/>.</returns>
    public static ElectricCurrent ToElectricCurrent(LuaState state, Value raw, string paramName)
    {
        if (TryConvertQuantity(state, raw, "A", paramName, out double amps))
            return ElectricCurrent.FromAmperes(amps);
        if (raw.Kind == ValueKind.String)
            return CameoUnitConverter.ToElectricCurrent(CameoQuantity.Parse(raw.ToText()));
        if (raw.TryToDouble(out double d) && double.IsFinite(d))
            return ElectricCurrent.FromAmperes(d);
        throw new ArgumentException($"Parameter '{paramName}' expects a Cameo current quantity (e.g., 4.0A or 500mA).");
    }

    /// <summary>Convert a Cameo <see cref="Value"/> into an <see cref="ElectricResistance"/>, failing closed on dimensional mismatch.</summary>
    /// <param name="state">Active Cameo VM state.</param>
    /// <param name="raw">Cameo value (<c>SharpUnits.Quantity</c> resistance literal, compact string like <c>"14 Ohm"</c>, or finite SI ohms).</param>
    /// <param name="paramName">Parameter name for diagnostic error messages.</param>
    /// <returns>Typed <see cref="ElectricResistance"/>.</returns>
    public static ElectricResistance ToElectricResistance(LuaState state, Value raw, string paramName)
    {
        if (TryConvertQuantity(state, raw, "Ohm", paramName, out double ohms))
            return ElectricResistance.FromOhms(ohms);
        if (raw.Kind == ValueKind.String)
            return CameoUnitConverter.ToElectricResistance(CameoQuantity.Parse(raw.ToText()));
        if (raw.TryToDouble(out double d) && double.IsFinite(d))
            return ElectricResistance.FromOhms(d);
        throw new ArgumentException($"Parameter '{paramName}' expects a Cameo resistance quantity (e.g., 14.0Ohm or 50mOhm).");
    }

    /// <summary>Convert a Cameo <see cref="Value"/> into a <see cref="Power"/> (including <c>dBm</c> strings or <c>bench.dbm(...)</c>).</summary>
    /// <param name="state">Active Cameo VM state.</param>
    /// <param name="raw">Cameo value (<c>SharpUnits.Quantity</c> power literal, compact string like <c>"10 dBm"</c>, or finite SI watts).</param>
    /// <param name="paramName">Parameter name for diagnostic error messages.</param>
    /// <returns>Typed <see cref="Power"/>.</returns>
    public static Power ToPower(LuaState state, Value raw, string paramName)
    {
        if (TryConvertQuantity(state, raw, "W", paramName, out double watts))
            return Power.FromWatts((decimal)watts);
        if (raw.Kind == ValueKind.String)
            return CameoUnitConverter.ToPower(CameoQuantity.Parse(raw.ToText()));
        if (raw.TryToDouble(out double d) && double.IsFinite(d))
            return Power.FromWatts((decimal)d);
        throw new ArgumentException($"Parameter '{paramName}' expects a Cameo power quantity (e.g., 120.0W, 5mW, or bench.dbm(10.0)).");
    }

    /// <summary>Convert a Cameo <see cref="Value"/> into a <see cref="Frequency"/>, failing closed on dimensional mismatch.</summary>
    /// <param name="state">Active Cameo VM state.</param>
    /// <param name="raw">Cameo value (<c>SharpUnits.Quantity</c> frequency literal, compact string like <c>"10 MHz"</c>, or finite SI hertz).</param>
    /// <param name="paramName">Parameter name for diagnostic error messages.</param>
    /// <returns>Typed <see cref="Frequency"/>.</returns>
    public static Frequency ToFrequency(LuaState state, Value raw, string paramName)
    {
        if (TryConvertQuantity(state, raw, "Hz", paramName, out double hz))
            return Frequency.FromHertz(hz);
        if (raw.Kind == ValueKind.String)
            return CameoUnitConverter.ToFrequency(CameoQuantity.Parse(raw.ToText()));
        if (raw.TryToDouble(out double d) && double.IsFinite(d))
            return Frequency.FromHertz(d);
        throw new ArgumentException($"Parameter '{paramName}' expects a Cameo frequency quantity (e.g., 10.0MHz or 2.4GHz).");
    }

    /// <summary>Convert a Cameo <see cref="Value"/> into a <see cref="Temperature"/> (supporting <c>SharpUnits.QuantityPoint</c>, Kelvin <c>SharpUnits.Quantity</c>, or Celsius strings/numbers).</summary>
    /// <param name="state">Active Cameo VM state.</param>
    /// <param name="raw">Cameo temperature value (<c>units.point(25, "degC")</c>, <c>298.15K</c>, <c>"77 degF"</c>, or finite Celsius number).</param>
    /// <param name="paramName">Parameter name for diagnostic error messages.</param>
    /// <returns>Typed <see cref="Temperature"/>.</returns>
    public static Temperature ToTemperature(LuaState state, Value raw, string paramName)
    {
        if (raw.Kind == ValueKind.Userdata && raw.O is IUserdata ud)
        {
            if (string.Equals(ud.TypeName, "SharpUnits.QuantityPoint", StringComparison.Ordinal))
            {
                Value toC = state.Index(raw, Value.FromText("to_celsius"), null);
                if (!toC.IsNil)
                {
                    Value[] res = state.Call(toC, [raw]);
                    if (res.Length > 0 && state.Index(res[0], Value.FromText("value"), null).TryToDouble(out double degC) && double.IsFinite(degC))
                        return Temperature.FromDegreesCelsius(degC);
                }
                throw new ArgumentException($"Parameter '{paramName}' could not convert SharpUnits.QuantityPoint to degrees Celsius.");
            }
            if (string.Equals(ud.TypeName, "SharpUnits.Quantity", StringComparison.Ordinal))
            {
                if (TryConvertQuantity(state, raw, "K", paramName, out double kelvins))
                    return Temperature.FromKelvins(kelvins);
            }
        }
        if (raw.Kind == ValueKind.String)
            return CameoUnitConverter.ToTemperature(CameoQuantity.Parse(raw.ToText()));
        if (raw.TryToDouble(out double c) && double.IsFinite(c))
            return Temperature.FromDegreesCelsius(c);
        throw new ArgumentException($"Parameter '{paramName}' expects a Cameo temperature (e.g., units.point(25, \"degC\"), 298.15K, or \"-40 degC\").");
    }

    /// <summary>Convert a Cameo <see cref="Value"/> into an <see cref="ElectricCapacitance"/>, failing closed on dimensional mismatch.</summary>
    /// <param name="state">Active Cameo VM state.</param>
    /// <param name="raw">Cameo value (<c>SharpUnits.Quantity</c> capacitance literal, compact string like <c>"1 uF"</c>, or finite SI farads).</param>
    /// <param name="paramName">Parameter name for diagnostic error messages.</param>
    /// <returns>Typed <see cref="ElectricCapacitance"/>.</returns>
    public static ElectricCapacitance ToElectricCapacitance(LuaState state, Value raw, string paramName)
    {
        if (TryConvertQuantity(state, raw, "F", paramName, out double farads))
            return ElectricCapacitance.FromFarads(farads);
        if (raw.Kind == ValueKind.String)
            return CameoUnitConverter.ToElectricCapacitance(CameoQuantity.Parse(raw.ToText()));
        if (raw.TryToDouble(out double d) && double.IsFinite(d))
            return ElectricCapacitance.FromFarads(d);
        throw new ArgumentException($"Parameter '{paramName}' expects a Cameo capacitance quantity (e.g., 1.0uF or 470nF).");
    }

    /// <summary>Convert a Cameo <see cref="Value"/> into a non-negative <see cref="TimeSpan"/> duration, failing closed on dimensional mismatch.</summary>
    /// <param name="state">Active Cameo VM state.</param>
    /// <param name="raw">Cameo value (<c>SharpUnits.Quantity</c> duration literal like <c>30s</c>/<c>500ms</c>, compact string, or finite seconds).</param>
    /// <param name="paramName">Parameter name for diagnostic error messages.</param>
    /// <returns>Non-negative <see cref="TimeSpan"/>.</returns>
    public static TimeSpan ToDuration(LuaState state, Value raw, string paramName)
    {
        if (TryConvertQuantity(state, raw, "s", paramName, out double seconds))
        {
            if (seconds < 0) throw new ArgumentException($"Parameter '{paramName}' duration must be non-negative.");
            return TimeSpan.FromSeconds(seconds);
        }
        if (raw.Kind == ValueKind.String)
            return CameoUnitConverter.ToDuration(CameoQuantity.Parse(raw.ToText()));
        if (raw.TryToDouble(out double d) && double.IsFinite(d) && d >= 0)
            return TimeSpan.FromSeconds(d);
        throw new ArgumentException($"Parameter '{paramName}' expects a non-negative Cameo duration (e.g., 30s or 500ms).");
    }

    /// <summary>Construct a native <c>SharpUnits.Quantity</c> Cameo value for passing into <c>.cameo</c> mock callbacks.</summary>
    /// <param name="state">Active Cameo VM state.</param>
    /// <param name="value">Numeric magnitude.</param>
    /// <param name="unitSymbol">SharpUnits unit symbol (for example, <c>"V"</c>, <c>"A"</c>, <c>"W"</c>, <c>"s"</c>).</param>
    /// <returns>Cameo <c>SharpUnits.Quantity</c> userdata value.</returns>
    public static Value MakeQuantity(LuaState state, double value, string unitSymbol)
    {
        Value unitsLib = state.Globals.Get(Value.FromText("units"));
        Value qtyFn = state.Index(unitsLib, Value.FromText("qty"), null);
        Value[] res = state.Call(qtyFn, [Value.FromFloat(value), Value.FromText(unitSymbol)]);
        if (res.Length == 0)
            throw new InvalidOperationException($"Failed to create Cameo units.qty({value}, \"{unitSymbol}\").");
        return res[0];
    }

    /// <summary>Construct a native <c>SharpUnits.QuantityPoint</c> temperature value in degrees Celsius.</summary>
    /// <param name="state">Active Cameo VM state.</param>
    /// <param name="degreesCelsius">Temperature in degrees Celsius.</param>
    /// <returns>Cameo <c>SharpUnits.QuantityPoint</c> userdata value.</returns>
    public static Value MakeCelsiusPoint(LuaState state, double degreesCelsius)
    {
        Value unitsLib = state.Globals.Get(Value.FromText("units"));
        Value ptFn = state.Index(unitsLib, Value.FromText("point"), null);
        Value[] res = state.Call(ptFn, [Value.FromFloat(degreesCelsius), Value.FromText("degC")]);
        if (res.Length == 0)
            throw new InvalidOperationException($"Failed to create Cameo units.point({degreesCelsius}, \"degC\").");
        return res[0];
    }

    private static bool TryConvertQuantity(LuaState state, Value raw, string expectedSiUnit, string paramName, out double siValue)
    {
        siValue = 0.0;
        if (raw.Kind != ValueKind.Userdata || raw.O is not IUserdata ud ||
            !string.Equals(ud.TypeName, "SharpUnits.Quantity", StringComparison.Ordinal))
        {
            return false;
        }

        Value inUnitFn = state.Index(raw, Value.FromText("in_unit"), null);
        if (inUnitFn.IsNil)
            throw new ArgumentException($"Parameter '{paramName}': SharpUnits.Quantity missing in_unit method.");

        Value[] converted;
        try
        {
            converted = state.Call(inUnitFn, [raw, Value.FromText(expectedSiUnit)]);
        }
        catch (LuaException ex)
        {
            throw new ArgumentException($"Dimensional mismatch on '{paramName}': expected unit '{expectedSiUnit}' ({ex.Message}).");
        }

        if (converted.Length == 0)
            throw new ArgumentException($"Parameter '{paramName}': SharpUnits in_unit returned no value.");

        Value scalar = state.Index(converted[0], Value.FromText("value"), null);
        if (scalar.TryToDouble(out double d) && double.IsFinite(d))
        {
            siValue = d;
            return true;
        }

        throw new ArgumentException($"Parameter '{paramName}': converted SharpUnits.Quantity value is not finite.");
    }
}
