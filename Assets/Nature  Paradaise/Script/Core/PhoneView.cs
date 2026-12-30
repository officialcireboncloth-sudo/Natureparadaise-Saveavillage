using UnityEngine;

/// <summary>Whether the world is drawn with the light settings for phones. In the editor a test can ask for them too.</summary>
public static class PhoneView
{
#if UNITY_EDITOR
    public const string TestKey = "PhoneView.Test";
    public static bool Active => Application.isMobilePlatform || UnityEditor.SessionState.GetBool(TestKey, false);
#else
    public static bool Active => Application.isMobilePlatform;
#endif
}
