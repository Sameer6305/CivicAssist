using CivicAssist.Api.Errors;
using HotChocolate.Execution;

namespace CivicAssist.Api.GraphQL;

/// <summary>
/// GraphQL counterpart of GlobalExceptionHandler: domain exceptions become errors with a stable code;
/// anything unexpected is logged and returned without internal details.
/// </summary>
public sealed class GraphQLErrorFilter(ILogger<GraphQLErrorFilter> logger) : IErrorFilter
{
    public IError OnError(IError error)
    {
        if (error.Exception is null)
            return error; // validation / authorization errors already have proper codes

        var code = error.Exception switch
        {
            NotFoundException => "NOT_FOUND",
            ConflictException => "CONFLICT",
            BusinessRuleException => "BUSINESS_RULE",
            ServiceUnavailableException => "SERVICE_UNAVAILABLE",
            _ => null
        };

        if (code is not null)
            return ErrorBuilder.FromError(error)
                .SetMessage(error.Exception.Message)
                .SetCode(code)
                .SetException(null)
                .Build();

        logger.LogError(error.Exception, "Unhandled GraphQL resolver exception at {Path}", error.Path);
        return ErrorBuilder.FromError(error)
            .SetMessage("An unexpected error occurred.")
            .SetCode("INTERNAL_ERROR")
            .SetException(null)
            .RemoveExtension("stackTrace")
            .Build();
    }
}
