namespace BikeShare.Domain.Common;

public class DomainValidationException : Exception
{
    public DomainValidationException(string message) : base(message) { }
}

public class UnauthorizedDomainException : Exception
{
    public UnauthorizedDomainException(string message) : base(message) { }
}

public class EntityNotFoundException : Exception
{
    public EntityNotFoundException(string message) : base(message) { }
}
