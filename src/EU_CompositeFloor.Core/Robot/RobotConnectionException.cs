using System;

namespace EU_CompositeFloor.Core.Robot
{
    public sealed class RobotConnectionException : Exception
    {
        public RobotConnectionException(string message) : base(message)
        {
        }

        public RobotConnectionException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
