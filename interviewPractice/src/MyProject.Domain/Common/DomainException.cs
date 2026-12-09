using System;
using System.Collections.Generic;
using System.Text;

namespace MyProject.Domain.Common
{
    public sealed class DomainException(string message, int statusCode = 400) : Exception(message)
    {
        public int StatusCode { get; } = statusCode;
    }
}
