using System;

namespace RiseOn.Notifications {
    /// <summary>Android channel and icon conventions shared by local and remote notifications.</summary>
    public static class NotificationAndroidChannels {
        public const string SmallIcon = "riseon_notification_small";
        internal static Action<string, string, string> register;
        internal static Func<string, bool?> read;

        /// <summary>Registers a default-importance channel. Android retains the user's overrides.</summary>
        public static void Register(string id, string name, string description) {
            if (register == null) throw new PlatformNotSupportedException("Android notification channels require an Android player.");
            register(id, name, description);
        }

        /// <summary>Returns null when the channel or Android backend is unavailable.</summary>
        public static bool? ReadAllowed(string id) { return read?.Invoke(id); }
    }
}