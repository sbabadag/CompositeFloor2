using System;

namespace EU_CompositeFloor.Core.Robot
{
    public sealed class RobotResultsException : Exception
    {
        public RobotResultsException(string message) : base(message)
        {
        }

        public RobotResultsException(string message, Exception innerException)
            : base(message, innerException)
        {
        }
    }
}
