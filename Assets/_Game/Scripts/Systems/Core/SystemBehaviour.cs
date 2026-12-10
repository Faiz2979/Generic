using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Generic.System
{
    public enum SystemState
    {
        Created,        // Awake selesai, belum diinisialisasi
        Initializing,   // OnInitialize sedang berjalan
        Ready,          // OnInitialize + (nanti) PostInitialize aman dipanggil
        Failed,         // OnInitialize error / timeout
        Destroyed
    }

    /// <summary>
    /// Daftar semua system yang hidup. System mendaftar sendiri di Awake
    /// dan keluar di OnDestroy, sehingga LoadingSystem tidak perlu polling.
    /// </summary>
    internal static class SystemRegistry
    {
        private static readonly List<BaseSystemBehaviour> All = new();

        public static event Action<BaseSystemBehaviour> Registered;
        public static event Action<BaseSystemBehaviour> Unregistered;

        // Aman jika "Enter Play Mode Options" (domain reload mati) dipakai.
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

        // Satu-satunya Awake. Subclass memakai OnAwake().
        private void Awake()
        {
            if (!TryClaimInstance())
            {
                State = SystemState.Destroyed;
                enabled = false;
                Destroy(this); // hanya komponen, bukan seluruh GameObject
                return;
            }

            _registered = true;
            SystemRegistry.Register(this);
            OnAwake();
        }

        private void OnDestroy()
        {
            // Duplikat yang ditolak tidak boleh menyentuh state instance asli.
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

        /// <summary>Hook singleton. Return false untuk menolak instance ini.</summary>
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