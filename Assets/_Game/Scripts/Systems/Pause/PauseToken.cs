
using System;

namespace Generic.System
{
    public sealed class PauseToken : IDisposable
    {
        private PauseSystem _owner;
        private readonly int _sceneHandle;
        private readonly long _requestId;

        internal PauseToken(
            PauseSystem owner,
            int sceneHandle,
            long requestId)
        {
            _owner = owner;
            _sceneHandle = sceneHandle;
            _requestId = requestId;
        }

        public void Dispose()
        {
            if (_owner == null)
                return;

            var owner = _owner;
            _owner = null;

            owner.Release(_sceneHandle, _requestId);
        }
    }
}
