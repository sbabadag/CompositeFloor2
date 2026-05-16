using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using EU_CompositeFloor.Core.Com;
using RobotOM;

namespace EU_CompositeFloor.Core.Robot
{
    /// <summary>
    /// Binds to Robot Structural Analysis via COM (RobotOM).
    /// RSA 2027 is 64-bit and may not register in the ROT; we fall back to COM activation.
    /// </summary>
    public sealed class RobotConnectionService : IDisposable
    {
        public static readonly string[] RobotProgIds =
        {
            "Robot.Application",
            "Robot.Application.1"
        };

        private static readonly Guid RobotClassId = new Guid("F7870790-CDE5-11D1-8FF1-00A02447BAAE");

        private RobotApplication _application;
        private bool _disposed;

        public bool IsConnected => _application != null;

        public RobotApplication Application
        {
            get
            {
                EnsureConnected();
                return _application;
            }
        }

        public void Connect()
        {
            if (_application != null)
            {
                return;
            }

            COMException lastComError = null;

            foreach (var progId in RobotProgIds)
            {
                try
                {
                    _application = (RobotApplication)Marshal.GetActiveObject(progId);
                    ValidateProjectOpen();
                    return;
                }
                catch (COMException ex)
                {
                    lastComError = ex;
                }
            }

            try
            {
                _application = ActivateRobotApplication();
                ValidateProjectOpen();
                return;
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidCastException)
            {
                throw BuildConnectionException(lastComError, ex);
            }
            catch (RobotConnectionException)
            {
                throw;
            }
            catch (Exception ex)
            {
                throw BuildConnectionException(lastComError, ex);
            }
        }

        public void Disconnect()
        {
            if (_application != null)
            {
                ComReleaseHelper.Release(_application);
                _application = null;
                ComReleaseHelper.CollectComGarbage();
            }
        }

        public void EnsureConnected()
        {
            if (_application == null)
            {
                throw new RobotConnectionException("Not connected to Robot. Call Connect() first.");
            }
        }

        private static RobotApplication ActivateRobotApplication()
        {
            foreach (var progId in RobotProgIds)
            {
                var type = Type.GetTypeFromProgID(progId, throwOnError: false);
                if (type == null)
                {
                    continue;
                }

                try
                {
                    return (RobotApplication)Activator.CreateInstance(type);
                }
                catch (COMException)
                {
                    // try next ProgID
                }
            }

            try
            {
                var type = Type.GetTypeFromCLSID(RobotClassId, throwOnError: true);
                return (RobotApplication)Activator.CreateInstance(type);
            }
            catch (Exception ex)
            {
                throw new COMException("Could not activate Robot.Application via COM.", ex);
            }
        }

        private void ValidateProjectOpen()
        {
            using (var scope = new ComScope())
            {
                var project = scope.Track(_application.Project);
                if (project == null)
                {
                    throw new RobotConnectionException(
                        "Connected to Robot, but no project is open. Open or create a model in RSA, then connect again.");
                }
            }
        }

        private static RobotConnectionException BuildConnectionException(
            COMException rotError,
            Exception activationError)
        {
            var robotRunning = Process.GetProcessesByName("robot").Length > 0;
            var rotHresult = rotError != null ? $" (ROT: 0x{rotError.ErrorCode:X8})" : string.Empty;
            var activateHresult = activationError is COMException com
                ? $" (Activate: 0x{com.ErrorCode:X8})"
                : string.Empty;

            if (robotRunning)
            {
                return new RobotConnectionException(
                    "Robot Structural Analysis is running, but this app could not attach via COM" +
                    rotHresult + activateHresult + ". " +
                    "Ensure a project is open in RSA, then try Connect again. " +
                    "If the problem continues, start RSA first, open your model, then launch this plugin. " +
                    "Run the plugin with the same Windows user as RSA (not as Administrator unless RSA is too).",
                    activationError);
            }

            return new RobotConnectionException(
                "Autodesk Robot Structural Analysis is not running or is not reachable via COM" +
                rotHresult + activateHresult + ". " +
                "Start RSA 2027, open a project, then click Connect again.",
                activationError);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            Disconnect();
            _disposed = true;
        }
    }
}
