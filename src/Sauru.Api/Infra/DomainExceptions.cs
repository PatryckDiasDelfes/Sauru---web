namespace Sauru.Api.Infra;

public class BusinessRuleException(string message) : Exception(message);

public class NotFoundException(string message) : Exception(message);

public class AccessDeniedException(string message) : Exception(message);

public class UnauthorizedException(string message) : Exception(message);
