using HarmonyLib;

namespace ComputerInterface.Extensions;

internal static class ReflectionExtensions {
    public static void InvokeMethod(this object target, string methodName, params object[] methodParameters) =>
        AccessTools.Method(target.GetType(), methodName).Invoke(target, methodParameters);

    public static void SetField(this object target, string fieldName, object newValue) =>
        AccessTools.Field(target.GetType(), fieldName).SetValue(target, newValue);

    public static T GetField<T>(this object target, string fieldName) =>
        (T)AccessTools.Field(target.GetType(), fieldName).GetValue(target);

    public static T GetProperty<T>(this object target, string propertyName) =>
        (T)AccessTools.Property(target.GetType(), propertyName).GetValue(target);
}
