using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Generic.System
{
    public enum SystemState
    {
        Created,        // Awake finished, not yet initialized
        Initializing,   // OnInitialize is running
        Ready,          // OnInitialize + (later) PostInitialize are safe to call
        Failed,         // OnInitialize error / timeout
        Destroyed
    }

    /// <summary>
    /// Tracks all live systems. Systems self-register in Awake and unregister
    /// in OnDestroy, so LoadingSystem does not need to poll.
    /// </summary>
    internal static class SystemRegistry
    {
        private static readonly List<BaseSystemBehaviour> All = new();

        public static event Action<BaseSystemBehaviour> Registered;
        public static event Action<BaseSystemBehaviour> Unregistered;

        // Safe when "Enter Play Mode Options" (domain reload disabled) is enabled.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            All.Clear();
            Registered = null;
            Unregistered = null;
        }

        public static void Register(BaseSystemBehaviour system)
        {
            All.Add(system);
            Registered?.Invoke(system);
        }

        public static void Unregister(BaseSystemBehaviour system)
        {
            All.Remove(system);
            Unregistered?.Invoke(system);
        }

        public static BaseSystemBehaviour[] Snapshot() => All.ToArray();
    }

    public abstract class BaseSystemBehaviour : MonoBehaviour
    {
        public virtual int Priority => 0;

        public SystemState State { get; internal set; } = SystemState.Created;

        private bool _registered;

        // Single Awake entry point; subclasses use OnAwake().
        private void Awake()
        {
            if (!TryClaimInstance())
            {
                State = SystemState.Destroyed;
                enabled = false;
                Destroy(this); // component only, not the entire GameObject
                return;
            }

            _registered = true;
            SystemRegistry.Register(this);
            OnAwake();
        }

        private void OnDestroy()
        {
            // Rejected duplicates must not touch the active instance's state.
            if (!_registered)
                return;

            _registered = false;
            State = SystemState.Destroyed;

            SystemRegistry.Unregister(this);

            try
            {
                OnSystemDestroy();
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                ReleaseInstance();
            }
        }

        /// <summary>Singleton hook. Return false to reject this instance.</summary>
        protected virtual bool TryClaimInstance() => true;
        protected virtual void ReleaseInstance() { }

        public virtual void OnAwake() { }

        public virtual IEnumerator OnInitialize()
        {
            yield return null;
        }

        public virtual void PostInitialize() { }

        public virtual void OnSystemDestroy() { }
    }

    /// <summary>
    /// Singleton-backed Unity system base class for <typeparamref name="T"/> that inherits
    /// <see cref="BaseSystemBehaviour"/> lifecycle hooks and <see cref="SystemRegistry"/>
    /// registration, while rejecting duplicate instances on Awake.
    /// </summary>
    /// <typeparam name="T">The derived <see cref="SystemBehaviour{T}"/> type itself.</typeparam>
    public abstract class SystemBehaviour<T> : BaseSystemBehaviour where T : SystemBehaviour<T>
    {
        public static T Instance { get; private set; }

        protected override bool TryClaimInstance()
        {
            if (Instance != null && !ReferenceEquals(Instance, this))
            {
                Debug.LogError(
                    $"Multiple instances of {typeof(T).Name} detected. " +
                    $"Removing duplicate component on '{name}'.",
                    this
                );
                return false;
            }

            Instance = (T)this;
            return true;
        }

        protected override void ReleaseInstance()
        {
            if (ReferenceEquals(Instance, this))
                Instance = null;
        }
    }
}