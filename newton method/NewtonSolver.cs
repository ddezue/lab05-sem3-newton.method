using System;
using System.Collections.Generic;

namespace NewtonMethod
{
  public enum OptimizationMode { Minimum, Maximum, Root }

  public class NewtonStep
  {
    public double X;
    public double Y;
  }

  public class NewtonResult
  {
    public List<NewtonStep> Steps = new List<NewtonStep>();
    public double Point;
    public double Value;
    public bool Success;
    public string Error = string.Empty;
    public string Warning = string.Empty;
    public OptimizationMode Mode;
  }

  public static class NewtonSolver
  {
    private const int MaxIterations = 100;
    private const int ScanSteps = 50;

    public static NewtonResult Solve(
        Func<double, double> function, double a, double b, double eps, OptimizationMode mode)
    {
      return Solve(function, a, b, eps, mode, null);
    }

    internal static NewtonResult Solve(
        Func<double, double> function, double a, double b, double eps, OptimizationMode mode,
        Func<double, double, bool>? isContinuousBetween)
    {
      var result = new NewtonResult { Mode = mode };

      if (function == null) { result.Error = "Функция не задана"; return result; }
      if (!double.IsFinite(a) || !double.IsFinite(b) || !double.IsFinite(b - a) || a >= b)
      {
        result.Error = "Требуется конечный интервал с a < b";
        return result;
      }
      if (!double.IsFinite(eps) || eps <= 0) { result.Error = "Точность e должна быть конечной и > 0"; return result; }
      if (mode != OptimizationMode.Minimum && mode != OptimizationMode.Maximum)
      {
        result.Error = "Выберите минимум или максимум";
        return result;
      }

      var samples = new NewtonStep[ScanSteps + 1];
      for (int i = 0; i <= ScanSteps; i++)
      {
        double x = i == ScanSteps ? b : a + (b - a) * (i / (double)ScanSteps);
        if (!TryEvaluate(function, x, out double y))
        {
          result.Error = "Функция не определена на всём интервале [a; b]";
          return result;
        }
        if (i > 0 && isContinuousBetween?.Invoke(samples[i - 1].X, x) == false)
        {
          result.Error = "Не удалось подтвердить непрерывность функции на [a; b]";
          return result;
        }

        samples[i] = new NewtonStep { X = x, Y = y };
      }

      result.Steps.Add(IsBetter(samples[^1].Y, samples[0].Y, mode) ? samples[^1] : samples[0]);

      for (int i = 1; i < ScanSteps; i++)
      {
        var steps = FindLocalExtremum(function, samples[i], a, b, eps);
        if (steps != null && IsBetter(steps[^1].Y, result.Steps[^1].Y, mode))
          result.Steps = steps;
      }

      // Если вблизи вершины производные не дают надёжного шага, уточняем её по значениям функции.
      for (int i = 0; i <= ScanSteps; i++)
      {
        var left = samples[Math.Max(0, i - 1)];
        var middle = samples[i];
        var right = samples[Math.Min(ScanSteps, i + 1)];
        if (IsBetter(left.Y, middle.Y, mode) || IsBetter(right.Y, middle.Y, mode) ||
            (left.Y == middle.Y && right.Y == middle.Y))
          continue;

        var best = RefineExtremum(function, left.X, right.X, middle, eps, mode);
        var current = result.Steps[^1];
        if (IsBetter(best.Y, current.Y, mode) &&
            (result.Steps.Count == 1 || Math.Abs(best.X - current.X) > eps))
          result.Steps = new List<NewtonStep> { best };
      }

      result.Point = result.Steps[^1].X;
      result.Value = result.Steps[^1].Y;
      if (result.Point == a || result.Point == b)
      {
        string kind = mode == OptimizationMode.Minimum ? "минимум" : "максимум";
        result.Warning = $"Глобальный {kind} находится на границе интервала [a; b].";
      }

      result.Success = true;
      return result;
    }

    private static List<NewtonStep>? FindLocalExtremum(
        Func<double, double> function, NewtonStep start, double a, double b, double eps)
    {
      var steps = new List<NewtonStep> { start };
      var current = start;
      for (int i = 0; i < MaxIterations; i++)
      {
        double x = current.X;
        double h = Math.Min(1e-4 * Math.Max(1, Math.Abs(x)), Math.Min(x - a, b - x));
        double leftX = Math.Max(a, x - h);
        double rightX = Math.Min(b, x + h);
        if (leftX >= x || rightX <= x ||
            !TryEvaluate(function, leftX, out double left) || !TryEvaluate(function, rightX, out double right))
          return null;

        // Отношение f′/f″ из центральных разностей. Масштаб значений сокращается.
        double scale = Math.Max(Math.Abs(current.Y), Math.Max(Math.Abs(left), Math.Abs(right)));
        double leftChange = ScaledDifference(left, current.Y, scale);
        double rightChange = ScaledDifference(right, current.Y, scale);
        double curvature = leftChange + rightChange;
        if (curvature == 0 || !double.IsFinite(curvature)) return null;

        double nextX = x - h * (rightChange - leftChange) / (2 * curvature);
        if (!double.IsFinite(nextX) || nextX <= a || nextX >= b ||
            !TryEvaluate(function, nextX, out double nextY))
          return null;

        if (nextX != x)
        {
          current = new NewtonStep { X = nextX, Y = nextY };
          steps.Add(current);
        }

        if (Math.Abs(nextX - x) <= eps) return steps;
      }

      return null;
    }

    private static double ScaledDifference(double value, double center, double scale)
    {
      double difference = value - center;
      return double.IsFinite(difference) ? difference / scale : value / scale - center / scale;
    }

    private static NewtonStep RefineExtremum(
        Func<double, double> function, double a, double b, NewtonStep best, double eps, OptimizationMode mode)
    {
      for (int i = 0; i < MaxIterations && b - a > eps; i++)
      {
        double third = (b - a) / 3;
        double left = a + third;
        double right = b - third;
        if (left <= a || right >= b || left >= right ||
            !TryEvaluate(function, left, out double leftValue) || !TryEvaluate(function, right, out double rightValue))
          break;

        if (IsBetter(leftValue, best.Y, mode)) best = new NewtonStep { X = left, Y = leftValue };
        if (IsBetter(rightValue, best.Y, mode)) best = new NewtonStep { X = right, Y = rightValue };

        if (IsBetter(leftValue, rightValue, mode)) b = right;
        else if (IsBetter(rightValue, leftValue, mode)) a = left;
        else { a = left; b = right; }
      }

      return best;
    }

    private static bool IsBetter(double candidate, double current, OptimizationMode mode) =>
        mode == OptimizationMode.Minimum ? candidate < current : candidate > current;

    internal static bool TryEvaluate(Func<double, double> function, double x, out double y)
    {
      try
      {
        y = function(x);
        return double.IsFinite(y);
      }
      catch
      {
        y = double.NaN;
        return false;
      }
    }
  }
}
