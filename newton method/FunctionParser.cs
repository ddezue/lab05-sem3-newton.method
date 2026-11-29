using System;
using System.Globalization;

namespace NewtonMethod
{
  public class FunctionParser
  {
    private abstract record Node
    {
      public int Depth { get; }

      protected Node(int depth = 1)
      {
        if (depth > MaxDepth) throw new FormatException("Формула слишком сложная");
        Depth = depth;
      }

      public abstract double Eval(double x);
      protected abstract ValueRange? GetRange(ValueRange x);

      public ValueRange? Range(ValueRange x)
      {
        var range = GetRange(x);
        return range is { IsFinite: true } ? range : null;
      }
    }

    private sealed record ConstNode : Node
    {
      private readonly double _value;
      public ConstNode(double value) { _value = value; }
      public override double Eval(double x) { return _value; }
      protected override ValueRange? GetRange(ValueRange x) => new ValueRange(_value, _value);
    }

    private sealed record VarNode : Node
    {
      public override double Eval(double x) { return x; }
      protected override ValueRange? GetRange(ValueRange x) => x;
    }

    private sealed record UnaryNode : Node
    {
      private readonly Node _operand;

      public UnaryNode(Node operand) : base(operand.Depth + 1)
      {
        _operand = operand;
      }

      public override double Eval(double x) => -_operand.Eval(x);

      protected override ValueRange? GetRange(ValueRange x)
      {
        return _operand.Range(x) is { } range ? new ValueRange(-range.Max, -range.Min) : null;
      }
    }

    private sealed record BinaryNode : Node
    {
      private readonly char _operator;
      private readonly Node _leftNode;
      private readonly Node _rightNode;
      private readonly bool _sameOperand;

      public BinaryNode(char op, Node leftNode, Node rightNode)
          : base(Math.Max(leftNode.Depth, rightNode.Depth) + 1)
      {
        _operator = op;
        _leftNode = leftNode;
        _rightNode = rightNode;
        _sameOperand = (op == '*' || op == '-') && leftNode.Equals(rightNode);
      }

      public override double Eval(double x)
      {
        double leftValue = _leftNode.Eval(x);
        double rightValue = _rightNode.Eval(x);
        EnsureFinite(leftValue);
        EnsureFinite(rightValue);

        switch (_operator)
        {
          case '+': return leftValue + rightValue;
          case '-': return leftValue - rightValue;
          case '*': return leftValue * rightValue;
          case '/':
            if (rightValue == 0.0)
              throw new DivideByZeroException("Деление на ноль");
            return leftValue / rightValue;
          case '^': return Math.Pow(leftValue, rightValue);
          default:
            throw new InvalidOperationException("Неизвестный оператор " + _operator);
        }
      }

      protected override ValueRange? GetRange(ValueRange x)
      {
        if (_leftNode.Range(x) is not { } left || _rightNode.Range(x) is not { } right)
          return null;

        return _operator switch
        {
          '+' => new ValueRange(left.Min + right.Min, left.Max + right.Max),
          '-' => _sameOperand ? new ValueRange(0, 0) : new ValueRange(left.Min - right.Max, left.Max - right.Min),
          '*' => _sameOperand ? left.Power(new ValueRange(2, 2)) : left.Apply(right, (a, b) => a * b),
          '/' => right.ContainsZero ? null : left.Apply(right, (a, b) => a / b),
          '^' => left.Power(right),
          _ => throw new InvalidOperationException("Неизвестный оператор " + _operator)
        };
      }
    }

    private sealed record FuncNode : Node
    {
      private readonly string _functionName;
      private readonly Node _argument;

      public FuncNode(string functionName, Node argument) : base(argument.Depth + 1)
      {
        _functionName = functionName;
        _argument = argument;
      }

      public override double Eval(double x)
      {
        double value = _argument.Eval(x);
        EnsureFinite(value);

        switch (_functionName)
        {
          case "sin": return Sin(value);
          case "cos": return Cos(value);
          case "tan":
            if (Cos(value) == 0)
              throw new ArithmeticException("Тангенс не определён в этой точке");
            return Math.Tan(value);
          case "exp": return Math.Exp(value);
          case "ln":
            if (value <= 0)
              throw new ArgumentException("ln от неположительного числа");
            return Math.Log(value);
          case "log":
            if (value <= 0)
              throw new ArgumentException("log от неположительного числа");
            return Math.Log10(value);
          case "sqrt":
            if (value < 0)
              throw new ArgumentException("sqrt от отрицательного числа");
            return Math.Sqrt(value);
          case "abs": return Math.Abs(value);
          default:
            throw new FormatException("Неизвестная функция " + _functionName);
        }
      }

      protected override ValueRange? GetRange(ValueRange x)
      {
        if (_argument.Range(x) is not { } arg) return null;

        return _functionName switch
        {
          "sin" => arg.Periodic(Math.PI / 2, Sin),
          "cos" => arg.Periodic(0, Cos),
          "tan" => TanRange(arg),
          "exp" => arg.Apply(Math.Exp),
          "ln" => arg.Min > 0 ? arg.Apply(Math.Log) : null,
          "log" => arg.Min > 0 ? arg.Apply(Math.Log10) : null,
          "sqrt" => arg.Min >= 0 ? arg.Apply(Math.Sqrt) : null,
          "abs" => arg.ContainsZero ? new ValueRange(0, Math.Max(-arg.Min, arg.Max)) : arg.Apply(Math.Abs),
          _ => throw new InvalidOperationException("Неизвестная функция " + _functionName)
        };
      }

      private static ValueRange? TanRange(ValueRange arg)
      {
        bool hasPole = arg.Min == arg.Max ? Cos(arg.Min) == 0 : arg.ContainsPhase(Math.PI / 2, Math.PI);
        return hasPole ? null : arg.Apply(Math.Tan);
      }

      // sin(pi) и cos(pi/2) в double дают остаток округления.
      private static double Sin(double value)
      {
        double sine = Math.Sin(value);
        return Math.Abs(sine) < 1e-14 && ValueRange.IsAtPhase(value, 0, Math.PI) ? 0 : sine;
      }

      private static double Cos(double value)
      {
        double cosine = Math.Cos(value);
        return Math.Abs(cosine) < 1e-14 && ValueRange.IsAtPhase(value, Math.PI / 2, Math.PI) ? 0 : cosine;
      }
    }

    private const int MaxDepth = 256;
    private readonly Node _rootNode;
    private readonly string _expression;
    private int _position;
    private int _parseDepth;

    public FunctionParser(string expression)
    {
      if (string.IsNullOrWhiteSpace(expression))
        throw new ArgumentException("Формула пустая");

      // В формулах допускаются и точка, и запятая как десятичный разделитель.
      _expression = expression.Replace(',', '.').ToLowerInvariant();

      _position = 0;
      _rootNode = ParseExpression();
      SkipWhitespace();

      if (_position < _expression.Length)
        throw new FormatException(
            "Неожиданный символ '" + _expression[_position] +
            "' в позиции " + _position);
    }

    public double Evaluate(double x)
    {
      EnsureFinite(x);
      double value = _rootNode.Eval(x);
      EnsureFinite(value);
      return value;
    }

    private static void EnsureFinite(double value)
    {
      if (!double.IsFinite(value))
        throw new ArithmeticException("Результат вычисления не является конечным числом");
    }

    internal bool IsContinuousBetween(double a, double b)
    {
      return IsContinuousBetween(a, b, 8);
    }

    private bool IsContinuousBetween(double a, double b, int subdivisions)
    {
      if (_rootNode.Range(new ValueRange(a, b)).HasValue) return true;

      // При делении и тангенсе разрыв может находиться между конечными отсчётами.
      // Уточняем интервал, если оценка диапазона оказалась слишком широкой.
      double midpoint = a + (b - a) * 0.5;
      return subdivisions > 0 && midpoint > a && midpoint < b &&
             IsContinuousBetween(a, midpoint, subdivisions - 1) &&
             IsContinuousBetween(midpoint, b, subdivisions - 1);
    }

    private void SkipWhitespace()
    {
      while (_position < _expression.Length && char.IsWhiteSpace(_expression[_position]))
        ++_position;
    }

    private Node ParseExpression()
    {
      Node leftNode = ParseTerm();
      SkipWhitespace();

      while (_position < _expression.Length)
      {
        char currentChar = _expression[_position];
        if (currentChar == '+')
        {
          ++_position;
          leftNode = new BinaryNode('+', leftNode, ParseTerm());
        }
        else if (currentChar == '-')
        {
          ++_position;
          leftNode = new BinaryNode('-', leftNode, ParseTerm());
        }
        else
          break;
        SkipWhitespace();
      }

      return leftNode;
    }

    private Node ParseTerm()
    {
      Node leftNode = ParseUnary();
      SkipWhitespace();

      while (_position < _expression.Length)
      {
        char currentChar = _expression[_position];
        if (currentChar == '*')
        {
          ++_position;
          leftNode = new BinaryNode('*', leftNode, ParseUnary());
        }
        else if (currentChar == '/')
        {
          ++_position;
          leftNode = new BinaryNode('/', leftNode, ParseUnary());
        }
        else
          break;
        SkipWhitespace();
      }

      return leftNode;
    }

    // Унарный знак имеет меньший приоритет, чем степень:
    // -x^2 трактуется как -(x^2), а (-x)^2 — как отдельная запись.
    private Node ParseUnary()
    {
      if (++_parseDepth > MaxDepth)
        throw new FormatException("Формула слишком сложная");

      SkipWhitespace();
      Node node;
      if (_position < _expression.Length && (_expression[_position] == '+' || _expression[_position] == '-'))
      {
        char sign = _expression[_position++];
        var operand = ParseUnary();
        node = sign == '-' ? new UnaryNode(operand) : operand;
      }
      else
        node = ParsePower();

      --_parseDepth;
      return node;
    }

    private Node ParsePower()
    {
      Node baseNode = ParsePrimary();
      SkipWhitespace();

      if (_position < _expression.Length && _expression[_position] == '^')
      {
        ++_position;
        Node exponentNode = ParseUnary();
        return new BinaryNode('^', baseNode, exponentNode);
      }

      return baseNode;
    }

    private Node ParsePrimary()
    {
      if (_position >= _expression.Length)
        throw new FormatException("Неожиданный конец выражения");

      char currentChar = _expression[_position];

      if (currentChar == '(')
      {
        ++_position;
        Node insideNode = ParseExpression();

        if (_position >= _expression.Length || _expression[_position] != ')')
          throw new FormatException("Не закрыта скобка");

        ++_position;
        return insideNode;
      }

      if (char.IsDigit(currentChar) || currentChar == '.')
        return new ConstNode(ParseNumber());

      if (char.IsLetter(currentChar))
        return ParseIdentifier();

      throw new FormatException("Недопустимый символ '" + currentChar + "'");
    }

    private double ParseNumber()
    {
      int numberStart = _position;
      bool hasDigit = false;

      while (_position < _expression.Length && char.IsDigit(_expression[_position]))
      {
        hasDigit = true;
        ++_position;
      }

      if (_position < _expression.Length && _expression[_position] == '.')
      {
        ++_position;
        while (_position < _expression.Length && char.IsDigit(_expression[_position]))
        {
          hasDigit = true;
          ++_position;
        }
      }

      if (!hasDigit)
        throw new FormatException("Некорректное число");

      // Поддержка научной записи, например 1.2e-3.
      if (_position < _expression.Length && _expression[_position] == 'e')
      {
        int exponentPosition = _position++;
        if (_position < _expression.Length &&
            (_expression[_position] == '+' || _expression[_position] == '-'))
          ++_position;

        int exponentDigits = _position;
        while (_position < _expression.Length && char.IsDigit(_expression[_position]))
          ++_position;

        if (exponentDigits == _position)
          _position = exponentPosition;
      }

      string numberText = _expression.Substring(numberStart, _position - numberStart);
      double parsedValue;

      if (!double.TryParse(numberText, NumberStyles.Float,
                           CultureInfo.InvariantCulture, out parsedValue) ||
          double.IsNaN(parsedValue) || double.IsInfinity(parsedValue))
        throw new FormatException("Некорректное число '" + numberText + "'");

      return parsedValue;
    }

    private Node ParseIdentifier()
    {
      int identifierStart = _position;

      while (_position < _expression.Length && char.IsLetter(_expression[_position]))
        ++_position;

      string identifierName = _expression.Substring(
          identifierStart, _position - identifierStart);

      SkipWhitespace();
      if (_position < _expression.Length && _expression[_position] == '(')
      {
        ++_position;
        Node argumentNode = ParseExpression();

        if (_position >= _expression.Length || _expression[_position] != ')')
          throw new FormatException("Не закрыта скобка после " + identifierName + "(...)");

        ++_position;

        switch (identifierName)
        {
          case "sin":
          case "cos":
          case "tan":
          case "exp":
          case "ln":
          case "log":
          case "sqrt":
          case "abs":
            return new FuncNode(identifierName, argumentNode);
          default:
            throw new FormatException($"Неизвестная функция '{identifierName}'");
        }
      }

      switch (identifierName)
      {
        case "x": return new VarNode();
        case "pi": return new ConstNode(Math.PI);
        case "e": return new ConstNode(Math.E);
        default:
          throw new FormatException($"Неизвестный идентификатор '{identifierName}'");
      }
    }
  }
}
