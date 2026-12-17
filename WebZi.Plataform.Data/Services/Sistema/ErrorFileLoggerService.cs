using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.Options;
using WebZi.Plataform.Domain.Options;

namespace WebZi.Plataform.Data.Services.Sistema;

public class ErrorFileLoggerService
{
    private readonly ErrorLogOptions _options;
    private readonly SemaphoreSlim _semaphore = new(1, 1);

    public ErrorFileLoggerService(IOptions<ErrorLogOptions> options)
    {
        _options = options.Value;
    }

    public Task LogExceptionAsync(string origem, string? numeroProcesso, Exception exception)
        => LogExceptionAsync(origem, numeroProcesso, exception, null);

    public async Task LogExceptionAsync(string origem, string? numeroProcesso, Exception exception, string? detalhes)
    {
        if (exception == null)
        {
            return;
        }

        string local = ExtractErrorLocation(exception);
        string motivo = FormatExceptionMessage(exception);
        await WriteLogAsync(origem, numeroProcesso, detalhes, local, motivo);
    }

    public async Task LogErrorAsync(string origem, string? numeroProcesso, string mensagemErro, string? detalhes = null)
    {
        if (string.IsNullOrWhiteSpace(mensagemErro))
        {
            return;
        }

        await WriteLogAsync(origem, numeroProcesso, detalhes, null, SanitizeSingleLine(mensagemErro));
    }

    private async Task WriteLogAsync(string origem, string? numeroProcesso, string? detalhes, string? local, string motivo)
    {
        try
        {
            string logDirectory = Path.Combine(AppContext.BaseDirectory, "Logs");
            Directory.CreateDirectory(logDirectory);

            string filePrefix = string.IsNullOrWhiteSpace(_options.FilePrefix)
                ? "erros"
                : _options.FilePrefix.Trim();

            string fileName = $"{filePrefix}-{DateTime.Now:yyyy-MM}.log";
            string filePath = Path.Combine(logDirectory, fileName);

            string processoSegment = !string.IsNullOrWhiteSpace(numeroProcesso)
                ? $" | Processo: {numeroProcesso.Trim()}"
                : string.Empty;

            string detalhesSegment = !string.IsNullOrWhiteSpace(detalhes)
                ? $" | Detalhes: {SanitizeSingleLine(detalhes)}"
                : string.Empty;

            string localSegment = !string.IsNullOrWhiteSpace(local)
                ? $" | Local: {local}"
                : string.Empty;

            string logLine = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}]{processoSegment}{detalhesSegment} | Origem: {origem}{localSegment} | Erro: {motivo}{Environment.NewLine}";

            await _semaphore.WaitAsync();
            try
            {
                await File.AppendAllTextAsync(filePath, logLine, Encoding.UTF8);
            }
            finally
            {
                _semaphore.Release();
            }
        }
        catch
        {
            // Não interrompe o fluxo principal caso haja falha de escrita em disco.
        }
    }

    private static string ExtractErrorLocation(Exception exception)
    {
        StackTrace stackTrace = new(exception, true);
        StackFrame[] frames = stackTrace.GetFrames();

        if (frames == null || frames.Length == 0)
        {
            return "Não identificado";
        }

        StackFrame targetFrame = frames.FirstOrDefault(f =>
            f.GetFileLineNumber() > 0 &&
            !string.IsNullOrWhiteSpace(f.GetFileName()) &&
            f.GetMethod()?.DeclaringType?.FullName?.StartsWith("WebZi.", StringComparison.Ordinal) == true)
            ?? frames.FirstOrDefault(f => f.GetFileLineNumber() > 0 && !string.IsNullOrWhiteSpace(f.GetFileName()))
            ?? frames[0];

        string fileName = !string.IsNullOrWhiteSpace(targetFrame.GetFileName())
            ? Path.GetFileName(targetFrame.GetFileName())
            : targetFrame.GetMethod()?.DeclaringType?.Name ?? "Desconhecido";

        int lineNumber = targetFrame.GetFileLineNumber();
        string methodName = targetFrame.GetMethod()?.Name ?? "Desconhecido";

        return lineNumber > 0
            ? $"{fileName}:{lineNumber} ({methodName})"
            : $"{fileName} ({methodName})";
    }

    private static string FormatExceptionMessage(Exception exception)
    {
        string mainType = exception.GetType().Name;
        string mainMessage = SanitizeSingleLine(exception.Message);

        Exception rootException = exception;
        while (rootException.InnerException != null)
        {
            rootException = rootException.InnerException;
        }

        if (ReferenceEquals(rootException, exception))
        {
            return $"{mainType}: {mainMessage}";
        }

        string rootType = rootException.GetType().Name;
        string rootMessage = SanitizeSingleLine(rootException.Message);
        return $"{mainType}: {mainMessage} -> {rootType}: {rootMessage}";
    }

    private static string SanitizeSingleLine(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        return text
            .Replace("\r\n", " ")
            .Replace("\n", " ")
            .Replace("\r", " ")
            .Trim();
    }
}
