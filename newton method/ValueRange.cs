namespace NewtonMethod
{
  internal readonly record struct ValueRange(double Min, double Max)
  {
    public bool IsFinite => double.IsFinite(Min) && double.IsFinite(Max);
    public bool ContainsZero => Min <= 0 && Max >= 0;

    public static ValueRange Between(double a, double b) => new(Math.Min(a, b), Math.Max(a, b));

    public ValueRange Apply(Func<double, double> operation) => Between(operation(Min), operation(Max));

    public ValueRange Apply(ValueRange other, Func<double, double, double> operation)
    {
      var low = Between(operation(Min, other.Min), operation(Min, other.Max));
      var high = Between(operation(Max, other.Min), operation(Max, other.Max));
      return new ValueRange(Math.Min(low.Min, high.Min), Math.Max(low.Max, high.Max));
    }

    public bool ContainsPhase(double phase, double period)
    {
      if (Min == Max) return IsAtPhase(Min, phase, period);

      return Math.Ceiling((Min - phase) / period) <= Math.Floor((Max - phase) / period);
    }

    public static bool IsAtPhase(double value, double phase, double period)
    {
      double cycle = Math.Round((value - phase) / period);
      return value == phase + cycle * period;
    }

    public ValueRange Periodic(double peakPhase, Func<double, double> operation)
    {
      var edges = Apply(operation);
      if (Min == Max) return edges;

      return new ValueRange(ContainsPhase(peakPhase - Math.PI, Math.Tau) ? -1 : edges.Min,
                            ContainsPhase(peakPhase, Math.Tau) ? 1 : edges.Max);
    }

    public ValueRange? Power(ValueRange exponent)
    {
      if (exponent.Min == exponent.Max)
      {
        double power = exponent.Min;
        if (power == 0) return new ValueRange(1, 1);
        if (power < 0 && ContainsZero) return null;
        if (Min < 0 && Math.Truncate(power) != power) return null;

        var edges = Apply(value => Math.Pow(value, power));
        return ContainsZero ? new ValueRange(Math.Min(0, edges.Min), edges.Max) : edges;
      }

      if (Min < 0 || (Min == 0 && exponent.Min <= 0)) return null;
      return Apply(exponent, Math.Pow);
    }
  }
}
