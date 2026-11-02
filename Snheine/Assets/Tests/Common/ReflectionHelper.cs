using System;
using System.Reflection;

public static class ReflectionHelper
{
    public static void SetPrivate<T>(object target, string fieldName, T value)
    {
        var f = target.GetType().GetField(fieldName,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (f == null) throw new Exception($"Field '{fieldName}' not found on {target.GetType().Name}");
        f.SetValue(target, value);
    }

    public static T GetPrivate<T>(object target, string fieldName)
    {
        var f = target.GetType().GetField(fieldName,
            BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        if (f == null) throw new Exception($"Field '{fieldName}' not found on {target.GetType().Name}");
        return (T)f.GetValue(target);
    }
}