namespace DoIt.Domain.Exceptions;

public abstract class DomainException(string message) : Exception(message);

public sealed class NotFoundException(string message) : DomainException(message);

public sealed class ConflictException(string message) : DomainException(message);

public sealed class ValidationDomainException(string message) : DomainException(message);

public sealed class UnauthorizedDomainException(string message) : DomainException(message);
