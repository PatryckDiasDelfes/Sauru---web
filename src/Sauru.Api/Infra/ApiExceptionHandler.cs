using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Npgsql;

namespace Sauru.Api.Infra;

public class ApiExceptionHandler(
    IProblemDetailsService problemDetailsService,
    ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    private static readonly Dictionary<string, string> DuplicateConstraintMessages = new(StringComparer.Ordinal)
    {
        ["uk_sauru_manager_user_login"] = "Já existe um gestor cadastrado com esse login.",
        ["ix_sauru_manager_user_login_lower"] = "Já existe um gestor cadastrado com esse login.",
        ["uk_sauru_manager_user_email"] = "Já existe um gestor cadastrado com esse e-mail.",
        ["ix_sauru_manager_user_email_lower"] = "Já existe um gestor cadastrado com esse e-mail."
    };

    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException && httpContext.RequestAborted.IsCancellationRequested)
        {
            httpContext.Response.StatusCode = 499;
            return true;
        }

        var traceCode = Activity.Current?.TraceId.ToString() ?? httpContext.TraceIdentifier;
        var (status, title, detail) = Classify(exception);

        if (status >= 500)
        {
            logger.LogError(
                exception,
                "Erro {Status} em {Method} {Path} (traceCode {TraceCode})",
                status,
                httpContext.Request.Method,
                httpContext.Request.Path,
                traceCode);
        }
        else if (exception is PostgresException)
        {
            logger.LogWarning(
                exception,
                "Restrição de banco em {Method} {Path} (traceCode {TraceCode})",
                httpContext.Request.Method,
                httpContext.Request.Path,
                traceCode);
        }

        var problem = new ProblemDetails
        {
            Status = status,
            Title = title,
            Detail = detail
        };
        problem.Extensions["traceCode"] = traceCode;

        httpContext.Response.StatusCode = status;
        return await problemDetailsService.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = httpContext,
            ProblemDetails = problem,
            Exception = exception
        });
    }

    public static (int Status, string Title, string Detail) Classify(Exception exception) => exception switch
    {
        UnauthorizedException e => (StatusCodes.Status401Unauthorized, "Não autorizado", e.Message),
        AccessDeniedException e => (StatusCodes.Status403Forbidden, "Acesso negado", e.Message),
        NotFoundException e => (StatusCodes.Status404NotFound, "Não encontrado", e.Message),
        BusinessRuleException e => (StatusCodes.Status422UnprocessableEntity, "Regra de negócio", e.Message),
        BadHttpRequestException e => (e.StatusCode, "Requisição inválida", "Os dados enviados não estão no formato esperado."),
        PostgresException pg => ClassifyDatabaseError(pg),
        NpgsqlException or TimeoutException => (
            StatusCodes.Status503ServiceUnavailable,
            "Banco indisponível",
            "Não foi possível comunicar com o banco de dados agora. Tente novamente em instantes."),
        _ => (
            StatusCodes.Status500InternalServerError,
            "Erro inesperado",
            "Ocorreu um erro interno inesperado. Se o problema persistir, informe o código de rastreamento ao suporte.")
    };

    private static (int Status, string Title, string Detail) ClassifyDatabaseError(PostgresException pg) => pg.SqlState switch
    {
        PostgresErrorCodes.UniqueViolation => (
            StatusCodes.Status409Conflict,
            "Registro duplicado",
            DuplicateConstraintMessages.GetValueOrDefault(
                pg.ConstraintName ?? string.Empty,
                "Já existe um registro com esses dados.")),
        PostgresErrorCodes.ForeignKeyViolation => (
            StatusCodes.Status409Conflict,
            "Registro vinculado",
            pg.Detail?.Contains("is still referenced", StringComparison.OrdinalIgnoreCase) == true
                ? "Este registro está vinculado a outros dados e não pode ser removido."
                : "Um dos itens referenciados não existe mais. Atualize os dados e tente novamente."),
        PostgresErrorCodes.CheckViolation => (
            StatusCodes.Status422UnprocessableEntity,
            "Dados fora da regra",
            "Algum valor informado está fora dos limites permitidos."),
        PostgresErrorCodes.NotNullViolation => (
            StatusCodes.Status400BadRequest,
            "Dados incompletos",
            "Um campo obrigatório não foi informado."),
        PostgresErrorCodes.StringDataRightTruncation or PostgresErrorCodes.NumericValueOutOfRange => (
            StatusCodes.Status400BadRequest,
            "Valor fora do limite",
            "Algum texto ou valor numérico excede o limite permitido."),
        PostgresErrorCodes.SerializationFailure
            or PostgresErrorCodes.DeadlockDetected
            or PostgresErrorCodes.LockNotAvailable => (
            StatusCodes.Status409Conflict,
            "Conflito de concorrência",
            "Outra operação atualizou estes dados simultaneamente. Tente novamente."),
        PostgresErrorCodes.QueryCanceled => (
            StatusCodes.Status503ServiceUnavailable,
            "Tempo limite excedido",
            "A consulta ao banco de dados demorou mais do que o esperado. Tente novamente em instantes."),
        PostgresErrorCodes.TooManyConnections
            or PostgresErrorCodes.CannotConnectNow
            or PostgresErrorCodes.AdminShutdown => (
            StatusCodes.Status503ServiceUnavailable,
            "Banco indisponível",
            "Não foi possível comunicar com o banco de dados agora. Tente novamente em instantes."),
        _ => (
            StatusCodes.Status500InternalServerError,
            "Erro no banco de dados",
            "O banco de dados recusou a operação. Informe o código de rastreamento ao suporte.")
    };
}
