using NewtonMethod;
using static NewtonMethod.OptimizationMode;

const double precision = 1e-7;
int checks = 0;

Expect("-3*x+7", -2, 3, Minimum, 3, -2);
Expect("-3*x+7", -2, 3, Maximum, -2, 13);
Expect("5", -2, 3, Minimum, -2, 5);
Expect("5", -2, 3, Maximum, -2, 5);
Expect("x^2 + 2*x - 6", -3, 2, Minimum, -1, -7);
Expect("(x-2)^2", -1, 1, Minimum, 1, 1);
Expect("1e12+(x-0.1234567)^2", -1, 2, Minimum, 0.1234567, 1e12, 1e-9);
Expect("exp(-1e12*(x-0.1234567)^2)", -1, 2, Maximum, 0.1234567, 1, 1e-10);
Expect("abs(x-0.01)", 0, 10, Minimum, 0.01, 0);
Expect("sqrt(2-x^2)", 0, 2, Minimum, Math.Sqrt(2), 0);
Expect("sqrt(x-0.137)", -1, 3, Minimum, 0.137, 0);
Expect("sqrt(-(x-0.137)^2)", -1, 3, Maximum, 0.137, 0);
Expect("ln(x)", -1, 4, Maximum, 4, Math.Log(4));
Expect("1/x", 0, 1, Minimum, 1, 1);
Expect("1/x", -1, 0, Maximum, -1, -1);
Expect("1/(x-0.07)^2", -1, 2, Minimum, 2, 1 / Math.Pow(1.93, 2));
Expect("(x^2-1)/(x-1)", 0, 2, Minimum, 0, 1);
Expect("(x^2-1)/(x-1)", 0, 2, Maximum, 2, 3);
Expect("tan(x)", Math.PI / 2, 2, Maximum, 2, Math.Tan(2));
Expect("(-2)^x", -1.5, 2.5, Minimum, 1, -2);
Expect("(-2)^x", -1.5, 2.5, Maximum, 2, 4);
Expect("x+5", 0, 0, Maximum, 0, 5);

ExpectFailure("1/x", 0, 1, Maximum, "не ограничена сверху");
ExpectFailure("1/x", -1, 2, Minimum, "не ограничена снизу");
ExpectFailure("ln(x)", -1, 4, Minimum, "не ограничена снизу");
ExpectFailure("tan(2*x+0.2)", -1, 3, Maximum, "не ограничена сверху");
ExpectFailure("1/cos(x)", 0, Math.PI / 2, Maximum, "не ограничена сверху");
ExpectFailure("1/(x-0.07)^2", -1, 2, Maximum, "не ограничена сверху");
ExpectFailure("sqrt(x)", -3, -1, Maximum, "нет точек области");
ExpectFailure("1/(x-x)", -2, 3, Minimum, "нет точек области");
ExpectFailure("(x^2-1)/(x-1)", 0, 1, Maximum, "не достигается");
ExpectFailure("sin(x)/x", -1, 1, Maximum, "не достигается");
ExpectFailure("exp(-1/x^2)", -0.001, 0.001, Minimum, "не достигается");
ExpectFailure("1/x", 0, 0, Minimum, "единственной точке");
ExpectFailure("x", 2, 1, Maximum, "a ≤ b");
ExpectFailure("x", 1, 2, Maximum, "Точность", 0);
ExpectFailure("exp(x)", -1000, 0, Minimum, "числового диапазона");
ExpectFailure("exp(x)", 0, 1000, Maximum, "числового диапазона");

var random = new Random(2026);
for (int i = 0; i < 50; i++)
{
  double a = random.NextDouble() * 15 - 10;
  double b = a + 0.01 + random.NextDouble() * 14;
  double center = random.NextDouble() * 12 - 5;
  double optimum = Math.Clamp(center, a, b);
  double far = Math.Abs(a - center) >= Math.Abs(b - center) ? a : b;
  string parabola = FormattableString.Invariant($"(x-({center:R}))^2");
  Expect(parabola, a, b, Minimum, optimum, Math.Pow(optimum - center, 2));
  Expect(parabola, a, b, Maximum, far, Math.Pow(far - center, 2));

  int frequency = random.Next(1, 12);
  double offset = random.NextDouble() * 2 - 1;
  double drift = 0.03 + random.NextDouble() * 0.5;
  string wave = FormattableString.Invariant($"sin({frequency}*x+({offset:R}))-({drift:R})*x");
  double Value(double x) => Math.Sin(frequency * x + offset) - drift * x;

  // Производная равна нулю при cos(frequency*x + offset) = drift/frequency.
  var candidates = new List<double> { a, b };
  double angle = Math.Acos(drift / frequency);
  foreach (double phase in new[] { angle, -angle })
  {
    double first = Math.Ceiling((frequency * a + offset - phase) / Math.Tau);
    double last = Math.Floor((frequency * b + offset - phase) / Math.Tau);
    for (double cycle = first; cycle <= last; cycle++)
      candidates.Add((phase + cycle * Math.Tau - offset) / frequency);
  }

  double minimum = candidates.MinBy(Value);
  double maximum = candidates.MaxBy(Value);
  Expect(wave, a, b, Minimum, minimum, Value(minimum));
  Expect(wave, a, b, Maximum, maximum, Value(maximum));
}

Console.WriteLine($"Проверок пройдено: {checks}");

void Expect(string formula, double a, double b, OptimizationMode mode, double x, double y, double eps = precision)
{
  var result = Solve(formula, a, b, mode, eps);
  if (!result.Success || Math.Abs(result.Point - x) > eps || Math.Abs(result.Value - y) > 1e-9 * (1 + Math.Abs(y)) ||
      result.Steps.Count == 0 || result.Steps[^1].X != result.Point || result.Steps.Any(step => step.X < a || step.X > b))
    throw new InvalidOperationException($"{mode} {formula} [{a}, {b}] ожидалось ({x}, {y}), получено ({result.Point}, {result.Value}). {result.Error}");
  checks++;
}

void ExpectFailure(string formula, double a, double b, OptimizationMode mode, string reason, double eps = precision)
{
  var result = Solve(formula, a, b, mode, eps);
  if (result.Success || result.Steps.Count != 0 || !result.Error.Contains(reason, StringComparison.Ordinal))
    throw new InvalidOperationException($"{mode} {formula} [{a}, {b}] ожидалось сообщение «{reason}», получено «{result.Error}».");
  checks++;
}

static NewtonResult Solve(string formula, double a, double b, OptimizationMode mode, double eps)
{
  var parser = new FunctionParser(formula);
  return NewtonSolver.Solve(parser.Evaluate, a, b, eps, mode);
}
