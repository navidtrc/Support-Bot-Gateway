using Framework.Core.Domain.Exceptions;

namespace dt_bots.Application.Exceptions;

public class UserBlockedException : DomainException
{
    public UserBlockedException() : base("User Blocked")
    {
    }
}