using System;
using System.Diagnostics.CodeAnalysis;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using ScottPlot.WinForms;

namespace NewtonMethod
{
  public partial class Form1 : Form
  {
    private TextBox _textBoxA;
    private TextBox _textBoxB;
    private TextBox _textBoxE;
    private TextBox _textBoxFormula;

    private RadioButton _radioMin;
    private RadioButton _radioMax;

    private FormsPlot _formsPlot;
    private TrackBar _yZoomTrackBar;

    private Label _labelResult;
    private Label _labelWarning;

    private Label _labelRootName;
    private Label _valueRoot;
    private Label _labelFunctionName;
    private Label _valueFunction;
    private Label _labelPrecisionName;
    private Label _valuePrecision;
    private Label _labelStepName;
    private Label _valueStep;

    private TableLayoutPanel _resultTable;

    // Кнопки шагов
    private Button _btnPrevStep;
    private Button _btnNextStep;
    private Button _btnFinalStep;

    private ToolTip _formulaToolTip;

    private readonly System.Windows.Forms.Timer _autoCalcTimer;

    private double _leftBound;
    private double _rightBound;
    private double _precision;

    private NewtonResult? _solverResult;
    private bool _hasPlot;
    private double _yCenter;
    private double _yHalfRange;
    private readonly List<ScottPlot.IPlottable> _stepPlottables = new();

    private int _currentStepIndex = 0;

    public Form1()
    {
      BuildUserInterface();

      _autoCalcTimer = new System.Windows.Forms.Timer { Interval = 300 };
      _autoCalcTimer.Tick += (sender, args) =>
      {
        _autoCalcTimer.Stop();
        TryAutoCalculate();
      };

      _textBoxA.TextChanged += (sender, args) => ScheduleAutoCalculate();
      _textBoxB.TextChanged += (sender, args) => ScheduleAutoCalculate();
      _textBoxE.TextChanged += (sender, args) => ScheduleAutoCalculate();
      _textBoxFormula.TextChanged += (sender, args) => ScheduleAutoCalculate();

      _radioMin.CheckedChanged += (sender, args) => ScheduleAutoCalculate();
      _radioMax.CheckedChanged += (sender, args) => ScheduleAutoCalculate();
    }

    private OptimizationMode CurrentMode => _radioMax.Checked ? OptimizationMode.Maximum : OptimizationMode.Minimum;

    protected override void Dispose(bool disposing)
    {
      if (disposing)
      {
        _autoCalcTimer.Dispose();
        _formulaToolTip.Dispose();
      }

      base.Dispose(disposing);
    }

    // ============================================================
    // ИНТЕРФЕЙС
    // ============================================================

    [MemberNotNull(nameof(_textBoxA), nameof(_textBoxB), nameof(_textBoxE), nameof(_textBoxFormula),
                   nameof(_radioMin), nameof(_radioMax), nameof(_formsPlot), nameof(_yZoomTrackBar),
                   nameof(_labelResult), nameof(_labelWarning), nameof(_resultTable),
                   nameof(_labelRootName), nameof(_valueRoot), nameof(_labelFunctionName), nameof(_valueFunction),
                   nameof(_labelPrecisionName), nameof(_valuePrecision), nameof(_labelStepName), nameof(_valueStep),
                   nameof(_btnPrevStep), nameof(_btnNextStep), nameof(_btnFinalStep), nameof(_formulaToolTip))]
    private void BuildUserInterface()
    {
      Text = "Метод Ньютона";
      Width = 1250;
      Height = 750;
      MinimumSize = new Size(950, 620);
      StartPosition = FormStartPosition.CenterScreen;
      Font = new Font("Segoe UI", 9.5F, FontStyle.Regular);
      BackColor = Color.FromArgb(245, 245, 245);

      // МЕНЮ
      var menuStrip = new MenuStrip();
      var calculateItem = new ToolStripMenuItem("Рассчитать");
      var clearItem = new ToolStripMenuItem("Очистить");
      calculateItem.Click += (s, e) => Calculate();
      clearItem.Click += (s, e) => ClearAll();
      menuStrip.Items.Add(calculateItem);
      menuStrip.Items.Add(clearItem);
      MainMenuStrip = menuStrip;
      Controls.Add(menuStrip);

      // ОБЩИЙ LAYOUT
      var rootLayout = new TableLayoutPanel
      {
        Dock = DockStyle.Fill,
        ColumnCount = 2,
        RowCount = 1,
        Padding = new Padding(15)
      };
      rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 420));
      rootLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      Controls.Add(rootLayout);

      // ЛЕВАЯ ПАНЕЛЬ
      var leftContainer = new TableLayoutPanel
      {
        Dock = DockStyle.Fill,
        ColumnCount = 1,
        RowCount = 2,
        Margin = new Padding(0)
      };
      leftContainer.RowStyles.Add(new RowStyle(SizeType.Absolute, 260));
      leftContainer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

      // --- ГРУППА: ПАРАМЕТРЫ ---
      var groupParams = new GroupBox
      {
        Text = " Параметры ",
        Dock = DockStyle.Fill,
        Font = new Font("Segoe UI", 10F, FontStyle.Bold),
        ForeColor = Color.FromArgb(60, 60, 60),
        Padding = new Padding(10, 15, 10, 10)
      };

      var paramsLayout = new TableLayoutPanel
      {
        Dock = DockStyle.Fill,
        ColumnCount = 2,
        RowCount = 6
      };
      paramsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 65));
      paramsLayout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

      for (int i = 0; i < 5; i++) paramsLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 38));
      paramsLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

      paramsLayout.Controls.Add(MakeLabel("a ="), 0, 0);
      _textBoxA = MakeTextBox();
      paramsLayout.Controls.Add(_textBoxA, 1, 0);

      paramsLayout.Controls.Add(MakeLabel("b ="), 0, 1);
      _textBoxB = MakeTextBox();
      paramsLayout.Controls.Add(_textBoxB, 1, 1);

      paramsLayout.Controls.Add(MakeLabel("e ="), 0, 2);
      _textBoxE = MakeTextBox();
      _textBoxE.Text = "0,0001";
      paramsLayout.Controls.Add(_textBoxE, 1, 2);

      paramsLayout.Controls.Add(MakeLabel("f(x) ="), 0, 3);
      var formulaPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
      formulaPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      formulaPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 35));
      _textBoxFormula = MakeTextBox();
      _textBoxFormula.Text = "x^2 + 2*x - 6";
      formulaPanel.Controls.Add(_textBoxFormula, 0, 0);

      var helpIcon = new Label
      {
        Text = "?",
        Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleCenter,
        Font = new Font("Segoe UI", 10F, FontStyle.Bold),
        ForeColor = Color.White,
        BackColor = Color.FromArgb(0, 120, 215),
        Cursor = Cursors.Help,
        Margin = new Padding(4, 6, 0, 6)
      };
      formulaPanel.Controls.Add(helpIcon, 1, 0);
      paramsLayout.Controls.Add(formulaPanel, 1, 3);

      paramsLayout.Controls.Add(MakeLabel("Режим:"), 0, 4);
      var modePanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Padding = new Padding(0, 6, 0, 0) };
      _radioMin = new RadioButton { Text = "Глоб. минимум", Checked = true, AutoSize = true, Margin = new Padding(0, 0, 15, 0) };
      _radioMax = new RadioButton { Text = "Глоб. максимум", AutoSize = true, Margin = new Padding(0) };
      modePanel.Controls.Add(_radioMin);
      modePanel.Controls.Add(_radioMax);
      paramsLayout.Controls.Add(modePanel, 1, 4);

      groupParams.Controls.Add(paramsLayout);
      leftContainer.Controls.Add(groupParams, 0, 0);

      // --- ГРУППА: РЕЗУЛЬТАТ ---
      var groupResult = new GroupBox
      {
        Text = " Результат ",
        Dock = DockStyle.Fill,
        Font = new Font("Segoe UI", 10F, FontStyle.Bold),
        ForeColor = Color.FromArgb(60, 60, 60),
        Padding = new Padding(10, 15, 10, 10),
        Margin = new Padding(0, 15, 0, 0)
      };

      _labelResult = new Label
      {
        Text = "Ожидание данных...",
        Dock = DockStyle.Fill,
        AutoSize = false,
        Font = new Font("Segoe UI", 10F, FontStyle.Bold),
        ForeColor = Color.Gray,
        TextAlign = ContentAlignment.MiddleLeft
      };

      _resultTable = CreateResultTable();
      _resultTable.Visible = false;

      _labelWarning = new Label
      {
        Text = "",
        Dock = DockStyle.Fill,
        AutoSize = false,
        Font = new Font("Segoe UI", 9F, FontStyle.Italic),
        ForeColor = Color.DarkOrange,
        TextAlign = ContentAlignment.TopLeft,
        Padding = new Padding(0, 10, 0, 0)
      };

      var resLayout = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, ColumnCount = 1 };
      resLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 35));
      resLayout.RowStyles.Add(new RowStyle(SizeType.Absolute, 140));
      resLayout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

      resLayout.Controls.Add(_labelResult, 0, 0);
      resLayout.Controls.Add(_resultTable, 0, 1);
      resLayout.Controls.Add(_labelWarning, 0, 2);

      groupResult.Controls.Add(resLayout);
      leftContainer.Controls.Add(groupResult, 0, 1);

      rootLayout.Controls.Add(leftContainer, 0, 0);

      // --- ПРАВАЯ ПАНЕЛЬ (ГРАФИК + КНОПКИ СНИЗУ) ---
      var plotContainer = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1, Margin = new Padding(15, 0, 0, 0) };
      plotContainer.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
      plotContainer.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));

      _formsPlot = new FormsPlot { Dock = DockStyle.Fill };
      plotContainer.Controls.Add(_formsPlot, 0, 0);

      var bottomPanel = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0) };
      bottomPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
      bottomPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 350));

      // Кнопки шагов (слева внизу)
      var stepPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(0, 8, 0, 0) };

      _btnPrevStep = new Button { Text = "← Пред.", Width = 80, Height = 28, Enabled = false, Font = new Font("Segoe UI", 9F) };
      _btnPrevStep.Click += (s, e) => ChangeStep(-1);

      _btnNextStep = new Button { Text = "След. →", Width = 80, Height = 28, Enabled = false, Font = new Font("Segoe UI", 9F) };
      _btnNextStep.Click += (s, e) => ChangeStep(1);

      _btnFinalStep = new Button { Text = "В конец", Width = 80, Height = 28, Enabled = false, Font = new Font("Segoe UI", 9F) };
      _btnFinalStep.Click += (s, e) => GoToFinalStep();

      stepPanel.Controls.Add(_btnPrevStep);
      stepPanel.Controls.Add(_btnNextStep);
      stepPanel.Controls.Add(_btnFinalStep);

      bottomPanel.Controls.Add(stepPanel, 0, 0);

      // Ползунок Y (справа внизу)
      var zoomPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.LeftToRight, Padding = new Padding(0, 5, 0, 0) };
      zoomPanel.Controls.Add(new Label { Text = "Масштаб Y:", AutoSize = true, Margin = new Padding(0, 8, 10, 0), ForeColor = Color.DimGray });

      _yZoomTrackBar = new TrackBar { Minimum = 10, Maximum = 300, Value = 100, TickFrequency = 20, Width = 180, AutoSize = false, Height = 30 };
      _yZoomTrackBar.Scroll += (s, e) => UpdateYZoom();
      zoomPanel.Controls.Add(_yZoomTrackBar);

      var lblZoom = new Label { Text = "1.0x", AutoSize = true, Margin = new Padding(10, 8, 0, 0), ForeColor = Color.DimGray };
      _yZoomTrackBar.ValueChanged += (s, e) => { lblZoom.Text = (_yZoomTrackBar.Value / 100.0).ToString("0.0") + "x"; };
      zoomPanel.Controls.Add(lblZoom);

      bottomPanel.Controls.Add(zoomPanel, 1, 0);
      plotContainer.Controls.Add(bottomPanel, 0, 1);

      rootLayout.Controls.Add(plotContainer, 1, 0);

      _formulaToolTip = new ToolTip { AutoPopDelay = 60000, InitialDelay = 150, ToolTipTitle = "Справка" };
      _formulaToolTip.SetToolTip(helpIcon, "Поддерживается: + - * / ^ ( )\nsin, cos, tan, exp, ln, log, sqrt, abs\npi, e\n\nДесятичный разделитель - точка или запятая.");
    }

    [MemberNotNull(nameof(_labelRootName), nameof(_valueRoot), nameof(_labelFunctionName), nameof(_valueFunction),
                   nameof(_labelPrecisionName), nameof(_valuePrecision), nameof(_labelStepName), nameof(_valueStep))]
    private TableLayoutPanel CreateResultTable()
    {
      var table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 4 };
      table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
      table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

      for (int i = 0; i < 4; i++) table.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));

      _labelRootName = CreateResultNameLabel("Точка экстремума");
      _valueRoot = CreateResultValueLabel();
      _labelFunctionName = CreateResultNameLabel("f(x)");
      _valueFunction = CreateResultValueLabel();
      _labelPrecisionName = CreateResultNameLabel("Точность");
      _valuePrecision = CreateResultValueLabel();

      _labelStepName = CreateResultNameLabel("Шаг:");
      _valueStep = CreateResultValueLabel();

      table.Controls.Add(_labelRootName, 0, 0); table.Controls.Add(_valueRoot, 1, 0);
      table.Controls.Add(_labelFunctionName, 0, 1); table.Controls.Add(_valueFunction, 1, 1);
      table.Controls.Add(_labelPrecisionName, 0, 2); table.Controls.Add(_valuePrecision, 1, 2);
      table.Controls.Add(_labelStepName, 0, 3); table.Controls.Add(_valueStep, 1, 3);

      return table;
    }

    private Label CreateResultNameLabel(string text) => new Label { Text = text, Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5F), TextAlign = ContentAlignment.MiddleLeft, ForeColor = Color.FromArgb(80, 80, 80) };
    private Label CreateResultValueLabel() => new Label { Text = "-", Dock = DockStyle.Fill, Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), TextAlign = ContentAlignment.MiddleLeft };
    private Label MakeLabel(string caption) => new Label { Text = caption, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, Font = new Font("Segoe UI", 9.5F), Padding = new Padding(0, 0, 8, 0) };
    private TextBox MakeTextBox() => new TextBox { Dock = DockStyle.Fill, Font = new Font("Segoe UI", 10F), Margin = new Padding(0, 4, 0, 4) };

    // ============================================================
    // ЛОГИКА
    // ============================================================

    private void ScheduleAutoCalculate()
    {
      _autoCalcTimer.Stop();
      _autoCalcTimer.Start();
    }

    private void TryAutoCalculate()
    {
      if (string.IsNullOrWhiteSpace(_textBoxA.Text) || string.IsNullOrWhiteSpace(_textBoxB.Text) ||
          string.IsNullOrWhiteSpace(_textBoxE.Text) || string.IsNullOrWhiteSpace(_textBoxFormula.Text))
      {
        ClearResult();
        return;
      }
      Calculate();
    }

    private void Calculate()
    {
      _autoCalcTimer.Stop();
      ResetInputColors();
      if (!TryParseDouble(_textBoxA.Text, out _leftBound)) { _textBoxA.BackColor = Color.MistyRose; ShowError("некорректное a"); return; }
      if (!TryParseDouble(_textBoxB.Text, out _rightBound)) { _textBoxB.BackColor = Color.MistyRose; ShowError("некорректное b"); return; }
      if (!TryParseDouble(_textBoxE.Text, out _precision)) { _textBoxE.BackColor = Color.MistyRose; ShowError("некорректное e"); return; }

      if (_leftBound >= _rightBound) { ShowError("должно выполняться a < b"); return; }
      if (_precision <= 0) { _textBoxE.BackColor = Color.MistyRose; ShowError("e должно быть > 0"); return; }

      double span = _rightBound - _leftBound;
      double margin = span * 0.1;
      double xMin = _leftBound - margin;
      double xMax = _rightBound + margin;
      if (!double.IsFinite(xMax - xMin) || !double.IsFinite(1e6 / (xMax - xMin)))
      {
        ShowError("интервал слишком широкий или слишком узкий для построения графика");
        return;
      }

      FunctionParser parser;
      try { parser = new FunctionParser(_textBoxFormula.Text); }
      catch (FormatException ex) { _textBoxFormula.BackColor = Color.MistyRose; ShowError("ошибка в формуле: " + ex.Message); return; }
      catch (ArgumentException ex) { _textBoxFormula.BackColor = Color.MistyRose; ShowError("ошибка в формуле: " + ex.Message); return; }

      _solverResult = NewtonSolver.Solve(parser.Evaluate, _leftBound, _rightBound, _precision, CurrentMode,
                                         parser.IsContinuousBetween);
      _currentStepIndex = 0;
      UpdateNavigationButtons();
      ShowResult();
      DrawFunction(parser, xMin, xMax);
    }

    private void ChangeStep(int delta)
    {
      if (_solverResult == null || _solverResult.Steps.Count == 0) return;

      _currentStepIndex = Math.Max(0, Math.Min(_solverResult.Steps.Count - 1, _currentStepIndex + delta));

      UpdateNavigationButtons();
      ShowResult();
      UpdatePlotSteps();
      _formsPlot.Refresh();
    }

    private void GoToFinalStep()
    {
      if (_solverResult == null || _solverResult.Steps.Count == 0) return;

      _currentStepIndex = _solverResult.Steps.Count - 1;

      UpdateNavigationButtons();
      ShowResult();
      UpdatePlotSteps();
      _formsPlot.Refresh();
    }

    private void UpdateNavigationButtons()
    {
      if (_solverResult == null || _solverResult.Steps.Count == 0)
      {
        _btnPrevStep.Enabled = false;
        _btnNextStep.Enabled = false;
        _btnFinalStep.Enabled = false;
        return;
      }

      _btnPrevStep.Enabled = _currentStepIndex > 0;
      _btnNextStep.Enabled = _currentStepIndex < _solverResult.Steps.Count - 1;
      _btnFinalStep.Enabled = _currentStepIndex < _solverResult.Steps.Count - 1;
    }

    private void ShowResult()
    {
      if (_solverResult == null) return;
      if (!_solverResult.Success)
      {
        ShowErrorMessage(_solverResult.Error);
        return;
      }

      _labelResult.Text = "Успешно найдено";
      _labelResult.ForeColor = Color.FromArgb(0, 120, 215);

      _labelRootName.Text = "Точка (x)";
      _labelFunctionName.Text = "f(x)";
      _valuePrecision.Text = _precision.ToString("G", CultureInfo.InvariantCulture);

      if (_solverResult.Steps.Count > 0)
      {
        var step = _solverResult.Steps[_currentStepIndex];
        _valueRoot.Text = FormatByPrecision(step.X, _precision);
        _valueFunction.Text = FormatByPrecision(step.Y, _precision);
        _valueStep.Text = $"{_currentStepIndex + 1} из {_solverResult.Steps.Count}";
      }
      else
      {
        _valueRoot.Text = FormatByPrecision(_solverResult.Point, _precision);
        _valueFunction.Text = FormatByPrecision(_solverResult.Value, _precision);
        _valueStep.Text = "0 из 0";
      }

      _labelWarning.Text = string.IsNullOrEmpty(_solverResult.Warning) ? "" : "⚠ " + _solverResult.Warning;
      _resultTable.Visible = true;
    }

    private void ShowError(string msg)
    {
      ShowErrorMessage(msg);
      ResetCalculation();
    }

    private void ShowErrorMessage(string msg)
    {
      _labelResult.Text = "Ошибка: " + msg;
      _labelResult.ForeColor = Color.FromArgb(220, 50, 50);
      _resultTable.Visible = false;
      _labelWarning.Text = "";
    }

    private void ClearResult()
    {
      _labelResult.Text = "Ожидание данных...";
      _labelResult.ForeColor = Color.Gray;
      _resultTable.Visible = false;
      _labelWarning.Text = "";
      ResetInputColors();
      ResetCalculation();
    }

    private void ResetCalculation()
    {
      _solverResult = null;
      _currentStepIndex = 0;
      UpdateNavigationButtons();
      _hasPlot = false;
      _stepPlottables.Clear();
      _formsPlot.Plot.Clear();
      _formsPlot.Plot.Title("График не построен");
      _formsPlot.Plot.Axes.AutoScale();
      _formsPlot.Refresh();
    }

    private void ResetInputColors()
    {
      _textBoxA.BackColor = SystemColors.Window;
      _textBoxB.BackColor = SystemColors.Window;
      _textBoxE.BackColor = SystemColors.Window;
      _textBoxFormula.BackColor = SystemColors.Window;
    }

    private void ClearAll()
    {
      _textBoxA.Text = ""; _textBoxB.Text = ""; _textBoxE.Text = "0,0001"; _textBoxFormula.Text = "";
      _autoCalcTimer.Stop();
      ClearResult();
    }

    private static string FormatByPrecision(double val, double eps)
    {
      if (eps < 1e-15 || Math.Abs(val) >= 1e16)
        return val.ToString("G", CultureInfo.InvariantCulture);

      int dec = 0;
      double tmp = Math.Abs(eps);
      while (tmp < 1.0 && dec < 15) { tmp *= 10.0; dec++; }
      if (dec < 1) dec = 1;
      string s = val.ToString("F" + dec, CultureInfo.InvariantCulture);
      if (s.Contains(".")) s = s.TrimEnd('0').TrimEnd('.');
      if (s == "-0") s = "0";
      return s;
    }

    private static bool TryParseDouble(string text, out double value)
    {
      text = (text ?? "").Trim().Replace(',', '.');
      return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && double.IsFinite(value);
    }

    // ============================================================
    // ГРАФИК
    // ============================================================

    private void DrawFunction(FunctionParser parser, double xMin, double xMax)
    {
      _formsPlot.Plot.Clear();
      _stepPlottables.Clear();

      const int samples = 600;
      var xs = new SortedSet<double> { xMin, _leftBound, _rightBound, xMax };
      if (xMin < 0 && xMax > 0) xs.Add(0);
      for (int i = 1; i < samples - 1; i++)
        xs.Add(xMin + (xMax - xMin) * (i / (double)(samples - 1)));

      var segment = new List<ScottPlot.Coordinates>();
      var ys = new List<double>();
      foreach (double x in xs)
      {
        if (!NewtonSolver.TryEvaluate(parser.Evaluate, x, out double y))
        {
          DrawSegment(segment);
          continue;
        }

        if (segment.Count > 0 && !parser.IsContinuousBetween(segment[^1].X, x))
          DrawSegment(segment);

        segment.Add(new ScottPlot.Coordinates(x, y));
        ys.Add(y);
      }
      DrawSegment(segment);

      var l1 = _formsPlot.Plot.Add.VerticalLine(_leftBound); l1.Color = ScottPlot.Color.FromSDColor(Color.Orange).WithAlpha(0.5); l1.LinePattern = ScottPlot.LinePattern.Dashed;
      var l2 = _formsPlot.Plot.Add.VerticalLine(_rightBound); l2.Color = ScottPlot.Color.FromSDColor(Color.Orange).WithAlpha(0.5); l2.LinePattern = ScottPlot.LinePattern.Dashed;
      UpdatePlotSteps();

      string modeStr = CurrentMode == OptimizationMode.Minimum ? "поиск min" : "поиск max";
      _formsPlot.Plot.Title($"f(x) = {_textBoxFormula.Text}   ({modeStr})");
      _formsPlot.Plot.Axes.SetLimitsX(xMin, xMax);

      SetBaseYLimits(ys);
      _hasPlot = true;
      UpdateYZoom();
    }

    private void DrawSegment(List<ScottPlot.Coordinates> points)
    {
      if (points.Count == 0) return;
      var scatter = _formsPlot.Plot.Add.Scatter(points.ToArray());
      scatter.Color = ScottPlot.Color.FromSDColor(Color.FromArgb(0, 120, 215));
      scatter.LineWidth = 2;
      scatter.MarkerSize = points.Count == 1 ? 4 : 0;
      points.Clear();
    }

    private void UpdatePlotSteps()
    {
      foreach (var plottable in _stepPlottables)
        _formsPlot.Plot.Remove(plottable);
      _stepPlottables.Clear();

      if (_solverResult == null || !_solverResult.Success || _solverResult.Steps.Count == 0) return;
      for (int i = 0; i <= _currentStepIndex; i++)
      {
        var step = _solverResult.Steps[i];

        var marker = _formsPlot.Plot.Add.Marker(step.X, step.Y);
        marker.Color = (i == _currentStepIndex) ? ScottPlot.Color.FromSDColor(Color.Red) : ScottPlot.Color.FromSDColor(Color.Gray);
        marker.Size = (i == _currentStepIndex) ? 12 : 7;
        _stepPlottables.Add(marker);

        if (i > 0)
        {
          var prev = _solverResult.Steps[i - 1];
          var line = _formsPlot.Plot.Add.Line(prev.X, prev.Y, step.X, step.Y);
          line.Color = ScottPlot.Color.FromSDColor(Color.DarkOrange);
          _stepPlottables.Add(line);
        }
      }
    }

    private void SetBaseYLimits(List<double> ys)
    {
      ys.Sort();
      double low = ys.Count == 0 ? -5 : ys[(int)(ys.Count * 0.02)];
      double high = ys.Count == 0 ? 5 : ys[(int)(ys.Count * 0.98)];
      if (_solverResult is { Success: true } result)
      {
        low = Math.Min(low, result.Value);
        high = Math.Max(high, result.Value);
      }

      _yCenter = low * 0.5 + high * 0.5;
      double minimumHalfRange = Math.Max(Math.Abs(_yCenter) * 1e-14, 1e-300);
      _yHalfRange = low == high ? Math.Max(1, Math.Abs(_yCenter) * 0.05) :
                    Math.Max((high * 0.5 - low * 0.5) * 1.2, minimumHalfRange);
    }

    private void UpdateYZoom()
    {
      if (!_hasPlot) return;

      double zoomFactor = _yZoomTrackBar.Value / 100.0;
      double halfRange = Math.Min(_yHalfRange / zoomFactor, double.MaxValue / 4);
      double yMin = Math.Max(_yCenter - halfRange, -double.MaxValue);
      double yMax = Math.Min(_yCenter + halfRange, double.MaxValue);
      if (yMin < yMax) _formsPlot.Plot.Axes.SetLimitsY(yMin, yMax);
      _formsPlot.Refresh();
    }
  }
}
