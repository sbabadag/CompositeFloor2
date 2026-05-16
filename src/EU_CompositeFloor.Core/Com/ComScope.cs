using System;
using System.Collections.Generic;

namespace EU_CompositeFloor.Core.Com
{
    /// <summary>
    /// Tracks COM objects created in a scope and releases them on dispose.
    /// </summary>
    public sealed class ComScope : IDisposable
    {
        private readonly Stack<object> _objects = new Stack<object>();
        private bool _disposed;

        public T Track<T>(T comObject) where T : class
        {
            if (comObject != null)
            {
                _objects.Push(comObject);
            }

            return comObject;
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            while (_objects.Count > 0)
            {
                ComReleaseHelper.Release(_objects.Pop());
            }

            ComReleaseHelper.CollectComGarbage();
            _disposed = true;
        }
    }
}
