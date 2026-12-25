using System;
using System.Diagnostics;
using System.Text.Json;

namespace TinyPyIDE
{
    public sealed class PythonSyntaxError
    {
        public int Line { get; init; }
        public int Column { get; init; }
        public int EndColumn { get; init; }
        public string Message { get; init; } = string.Empty;
    }

    public sealed class PythonSyntaxChecker
    {
        private const string CheckScript = "import ast,json,sys\nsource=sys.stdin.read()\ntry:\n ast.parse(source)\nexcept SyntaxError as e:\n print(json.dumps({'line':e.lineno or 1,'column':e.offset or 1,'end_column':getattr(e,'end_offset',None) or (e.offset or 1),'message':e.msg},ensure_ascii=False))\nelse:\n print('{}')";

        private readonly string pythonExecutable;

        public PythonSyntaxChecker(string pythonExecutable = "python")
        {
            this.pythonExecutable = string.IsNullOrWhiteSpace(pythonExecutable) ? "python" : pythonExecutable;
        }

        public PythonSyntaxError? Check(string source)
        {
            try
            {
                using var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = pythonExecutable,
                        RedirectStandardInput = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        StandardInputEncoding = System.Text.Encoding.UTF8,
                        StandardOutputEncoding = System.Text.Encoding.UTF8
                    }
                };
                process.StartInfo.ArgumentList.Add("-c");
                process.StartInfo.ArgumentList.Add(CheckScript);

                if (!process.Start()) return null;
                process.StandardInput.Write(source ?? string.Empty);
                process.StandardInput.Close();

                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit(2000);
                if (!process.HasExited) process.Kill(true);

                var error = JsonSerializer.Deserialize<CheckerResult>(
                    output.Trim(),
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
                if (error == null || error.Line <= 0) return null;

                return new PythonSyntaxError
                {
                    Line = error.Line,
                    Column = Math.Max(1, error.Column),
                    EndColumn = Math.Max(error.Column, error.EndColumn),
                    Message = error.Message ?? string.Empty
                };
            }
            catch
            {
                return null;
            }
        }

        private sealed class CheckerResult
        {
            public int Line { get; set; }
            public int Column { get; set; }
            public int EndColumn { get; set; }
            public string? Message { get; set; }
        }
    }
}
