using System;
using System.Runtime.InteropServices;

namespace EU_CompositeFloor.Core.Com
{
    /// <summary>
    /// Centralized COM object release to avoid Robot.exe hanging after plugin shutdown.
    /// </summary>
    public static class ComReleaseHelper
    {
        public static void Release(object comObject)
        {
            if (comObject == null || !Marshal.IsComObject(comObject))
            {
                return;
            }

            try
            {
                while (Marshal.ReleaseComObject(comObject) > 0)
                {
                }
            }
            catch
            {
                // Object may already be disconnected; ignore.
            }
        }

        public static void Release(params object[] comObjects)
        {
            if (comObjects == null)
            {
                return;
            }

            foreach (var obj in comObjects)
            {
                Release(obj);
            }
        }

        /// <summary>
        /// Forces finalization of RCW wrappers. Use sparingly after bulk COM work.
        /// </summary>
        public static void CollectComGarbage()
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }
    }
}
