using BepInEx.Bootstrap;
using GorillaComputer.Models;
using GorillaComputer.Tools;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

namespace GorillaComputer.Behaviours
{
    /// <summary>
    /// Lightweight reflection-only bridge that discovers external BepInEx mods
    /// implementing ComputerInterface entry interfaces (IComputerModEntry or
    /// IComputerViewEntry) and wraps them as native MonkeOS ComputerScreen tabs.
    /// </summary>
    internal class LegacyCIViewScreen : ComputerScreen
    {
        private string _entryName = "CI Mod";
        private Type _viewType;
        private object _viewInstance;
        private Type _activeViewType;
        private readonly Dictionary<Type, object> _viewCache = new();
        private MethodInfo _onShowMethod;
        private MethodInfo _onKeyMethod;
        private MethodInfo _updateScreenMethod;
        private MethodInfo _getViewTextMethod;
        private PropertyInfo _textProperty;
        private Type _keyEnumType;
        private string _cachedText = "";
        private bool _initialized;

        public override string Title => _entryName;
        public override string Summary => Main.Instance != null && Main.Instance.IsClassicMode
            ? "[UP/DOWN] Navigate | [A/D] Left/Right | [ENTER] Select | [DEL] Back"
            : "[W/S] Up/Down | [A/D] Left/Right | [ENTER] Select | [OPT 1-3] Actions";

        internal static void DiscoverAndRegister(Main main)
        {
            if (main == null) return;

            Assembly selfAsm = typeof(LegacyCIViewScreen).Assembly;
            var candidateAssemblies = new HashSet<Assembly>();

            try
            {
                foreach (var plugin in Chainloader.PluginInfos.Values)
                {
                    if (plugin?.Instance == null) continue;
                    var asm = plugin.Instance.GetType().Assembly;
                    if (asm != null && asm != selfAsm)
                        candidateAssemblies.Add(asm);
                }
            }
            catch (Exception ex)
            {
                Logging.Warning($"[LegacyCIViewScreen] Error reading Chainloader assemblies: {ex.Message}");
            }

            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    if (asm == null || asm == selfAsm || asm.IsDynamic) continue;
                    string asmName = asm.GetName().Name ?? "";
                    if (asmName == "ComputerInterface" || asmName == "ComputerInterface.BepInEx" || asmName == "CustomCosmetics" ||
                        asmName.StartsWith("System") || asmName.StartsWith("Microsoft") ||
                        asmName.StartsWith("Unity") || asmName.StartsWith("Mono") ||
                        asmName.StartsWith("BepInEx") || asmName.StartsWith("0Harmony") ||
                        asmName.StartsWith("Photon") || asmName.StartsWith("Assembly-CSharp") ||
                        asmName.StartsWith("mscorlib") || asmName.StartsWith("netstandard"))
                    {
                        continue;
                    }
                    candidateAssemblies.Add(asm);
                }
            }
            catch { }

            var registeredViewTypes = new HashSet<Type>();

            foreach (var asm in candidateAssemblies)
            {
                Type[] types;
                try
                {
                    types = asm.GetTypes();
                }
                catch (ReflectionTypeLoadException rtle)
                {
                    types = rtle.Types.Where(t => t != null).ToArray();
                }
                catch
                {
                    continue;
                }

                foreach (var type in types)
                {
                    if (type == null || type.IsInterface || type.IsAbstract) continue;

                    Type[] interfaces;
                    try { interfaces = type.GetInterfaces(); }
                    catch { continue; }

                    bool isToniEntry = interfaces.Any(i => i.Name == "IComputerModEntry");
                    bool isViewEntry = interfaces.Any(i => i.Name == "IComputerViewEntry");
                    if (!isToniEntry && !isViewEntry) continue;

                    try
                    {
                        object entryObj = InstantiateObject(type);
                        if (entryObj == null) continue;

                        string entryName = type.GetProperty("EntryName")?.GetValue(entryObj) as string;
                        if (string.IsNullOrWhiteSpace(entryName))
                            entryName = type.Name;

                        Type viewType = (type.GetProperty("EntryViewType") ?? type.GetProperty("EntryComputerView"))
                            ?.GetValue(entryObj) as Type;

                        if (viewType == null || !registeredViewTypes.Add(viewType))
                            continue;

                        var bridge = main.gameObject.AddComponent<LegacyCIViewScreen>();
                        bridge.enabled = false;
                        bridge.Configure(entryName, viewType);
                        main.RegisterScreen(bridge);

                        Logging.Info($"[LegacyCIViewScreen] Bridged external CI mod: {entryName} ({viewType.FullName})");
                    }
                    catch (Exception ex)
                    {
                        Logging.Warning($"[LegacyCIViewScreen] Skipped {type.FullName}: {ex.Message}");
                    }
                }
            }
        }

        internal void Configure(string entryName, Type viewType)
        {
            _entryName = string.IsNullOrWhiteSpace(entryName) ? "CI Mod" : entryName;
            _viewType = viewType;
        }

        private void EnsureViewInitialized()
        {
            if (_initialized || _viewType == null) return;
            _initialized = true;

            try
            {
                SwitchToView(_viewType, Array.Empty<object>(), invokeOnShow: false);
            }
            catch (Exception ex)
            {
                Exception rootEx = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                Logging.Error($"[LegacyCIViewScreen] Failed initializing {_viewType.FullName}: {rootEx}");
                _cachedText = $"<color=red>Failed to load {_entryName}: {rootEx.Message}</color>";
            }
        }

        private void SwitchToView(Type targetType, object[] args, bool invokeOnShow)
        {
            if (targetType == null) return;

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            if (!_viewCache.TryGetValue(targetType, out object instance) || instance == null)
            {
                instance = InstantiateObject(targetType);
                if (instance == null) return;

                _viewCache[targetType] = instance;

                if (instance is INotifyPropertyChanged notify)
                {
                    notify.PropertyChanged += (_, e) =>
                    {
                        if (!ReferenceEquals(instance, _viewInstance)) return;
                        if (string.IsNullOrEmpty(e?.PropertyName) || e.PropertyName == "Text")
                        {
                            RefreshCachedText();
                            if (enabled) UpdateScreen(_cachedText);
                        }
                    };
                }

                var switchEvt = targetType.GetEvent("OnViewSwitchRequest", flags);
                if (switchEvt?.EventHandlerType != null)
                {
                    var invoke = switchEvt.EventHandlerType.GetMethod("Invoke");
                    var parms = invoke?.GetParameters();
                    if (parms != null && parms.Length == 1)
                    {
                        var argParam = Expression.Parameter(parms[0].ParameterType, "args");
                        var method = typeof(LegacyCIViewScreen).GetMethod(nameof(HandleViewSwitchRequest), BindingFlags.Instance | BindingFlags.NonPublic);
                        var call = Expression.Call(Expression.Constant(this), method, Expression.Convert(argParam, typeof(object)));
                        var handler = Expression.Lambda(switchEvt.EventHandlerType, call, argParam).Compile();
                        switchEvt.AddEventHandler(instance, handler);
                    }
                }
            }

            if (_activeViewType != null && _activeViewType != targetType)
            {
                targetType.GetProperty("CallerViewType", flags)?.SetValue(instance, _activeViewType);
                targetType.GetProperty("CallerComputerView", flags)?.SetValue(instance, _activeViewType);
            }

            _activeViewType = targetType;
            _viewInstance = instance;

            _onShowMethod = targetType.GetMethod("OnShow", flags)
                         ?? targetType.GetMethod("OnViewShown", flags);

            _onKeyMethod = targetType.GetMethod("OnKeyPressed", flags)
                        ?? targetType.GetMethod("OnButtonPressed", flags);

            _keyEnumType = null;
            if (_onKeyMethod != null)
            {
                var parms = _onKeyMethod.GetParameters();
                if (parms.Length == 1 && parms[0].ParameterType.IsEnum)
                    _keyEnumType = parms[0].ParameterType;
            }

            _updateScreenMethod = targetType.GetMethod("UpdateViewScreen", flags)
                               ?? targetType.GetMethod("Redraw", flags);

            _getViewTextMethod = targetType.GetMethod("GetViewText", flags);
            _textProperty = targetType.GetProperty("Text", flags);

            if (invokeOnShow)
            {
                InvokeOnShow(args);
            }
        }

        private void HandleViewSwitchRequest(object args)
        {
            if (args == null) return;
            try
            {
                Type argsType = args.GetType();
                Type destType = argsType.GetProperty("DestinationViewType")?.GetValue(args) as Type;
                object[] switchArgs = argsType.GetProperty("Args")?.GetValue(args) as object[] ?? Array.Empty<object>();

                if (destType == null || destType.Name == "MainMenuView")
                {
                    destType = _viewType;
                }

                SwitchToView(destType, switchArgs, invokeOnShow: true);
                if (enabled) UpdateScreen(_cachedText);
            }
            catch (Exception ex)
            {
                Logging.Error($"[LegacyCIViewScreen] View switch error in {_entryName}: {ex.Message}");
            }
        }

        private void InvokeOnShow(object[] args)
        {
            if (_viewInstance == null) return;
            if (_onShowMethod != null)
            {
                var parms = _onShowMethod.GetParameters();
                if (parms.Length == 1)
                    _onShowMethod.Invoke(_viewInstance, [args ?? Array.Empty<object>()]);
                else if (parms.Length == 0)
                    _onShowMethod.Invoke(_viewInstance, null);
            }
            _updateScreenMethod?.Invoke(_viewInstance, null);
            RefreshCachedText();
        }

        private static object InstantiateObject(Type type)
        {
            try
            {
                return Activator.CreateInstance(type);
            }
            catch (MissingMethodException)
            {
                var ctor = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                    .OrderBy(c => c.GetParameters().Length)
                    .FirstOrDefault();
                if (ctor == null) throw;

                var parms = ctor.GetParameters();
                var args = new object[parms.Length];
                for (int i = 0; i < parms.Length; i++)
                {
                    args[i] = ResolveConstructorArg(parms[i]);
                }
                return ctor.Invoke(args);
            }
        }

        private static object ResolveConstructorArg(ParameterInfo p)
        {
            Type pt = p.ParameterType;
            foreach (var plugin in Chainloader.PluginInfos.Values)
            {
                if (plugin?.Instance != null && pt.IsInstanceOfType(plugin.Instance))
                    return plugin.Instance;
            }
            if (typeof(UnityEngine.Object).IsAssignableFrom(pt))
            {
                var found = UnityEngine.Object.FindFirstObjectByType(pt);
                if (found != null) return found;
            }
            if (!pt.IsInterface && !pt.IsAbstract)
            {
                try { return Activator.CreateInstance(pt); } catch { }
            }
            if (p.HasDefaultValue) return p.DefaultValue;
            return pt.IsValueType ? Activator.CreateInstance(pt) : null;
        }

        public override void OnScreenShow()
        {
            EnsureViewInitialized();
            if (_viewInstance == null) return;

            try
            {
                InvokeOnShow(Array.Empty<object>());
            }
            catch (Exception ex)
            {
                Exception rootEx = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                Logging.Error($"[LegacyCIViewScreen] OnScreenShow error in {_entryName}: {rootEx}");
                _cachedText = $"<color=red>Error in {_entryName}: {rootEx.Message}</color>";
            }
        }

        public override string GetContent()
        {
            if (!_initialized)
                EnsureViewInitialized();

            if (string.IsNullOrEmpty(_cachedText) && _viewInstance != null)
                RefreshCachedText();

            return string.IsNullOrEmpty(_cachedText) ? $"{_entryName}\n\nNo content available." : _cachedText;
        }

        public override void ProcessScreen(KeyBinding key)
        {
            EnsureViewInitialized();
            if (_viewInstance == null || _onKeyMethod == null || _keyEnumType == null) return;

            if (!TryMapKeyToEnum(key, _keyEnumType, out object mappedKey))
                return;

            try
            {
                _onKeyMethod.Invoke(_viewInstance, [mappedKey]);
                RefreshCachedText();
                UpdateScreen(_cachedText);
            }
            catch (Exception ex)
            {
                Exception rootEx = ex is TargetInvocationException tie && tie.InnerException != null ? tie.InnerException : ex;
                Logging.Error($"[LegacyCIViewScreen] Key {key} error in {_entryName}: {rootEx}");
                _cachedText = $"<color=red>Error: {rootEx.Message}</color>";
                UpdateScreen(_cachedText);
            }
        }

        private void RefreshCachedText()
        {
            if (_viewInstance == null) return;
            try
            {
                string text = _textProperty?.GetValue(_viewInstance) as string;
                if (string.IsNullOrEmpty(text) && _getViewTextMethod != null && _getViewTextMethod.GetParameters().Length == 0)
                {
                    text = _getViewTextMethod.Invoke(_viewInstance, null) as string;
                }
                if (text != null)
                    _cachedText = text;
            }
            catch (Exception ex)
            {
                Logging.Warning($"[LegacyCIViewScreen] Text read error in {_entryName}: {ex.Message}");
            }
        }

        private static bool TryMapKeyToEnum(KeyBinding key, Type enumType, out object enumValue)
        {
            bool classicMode = Main.Instance != null && Main.Instance.IsClassicMode;
            string[] candidates = key switch
            {
                KeyBinding.zero => ["NUM0", "0", "Zero"],
                KeyBinding.one => ["NUM1", "1", "One"],
                KeyBinding.two => ["NUM2", "2", "Two"],
                KeyBinding.three => ["NUM3", "3", "Three"],
                KeyBinding.four => ["NUM4", "4", "Four"],
                KeyBinding.five => ["NUM5", "5", "Five"],
                KeyBinding.six => ["NUM6", "6", "Six"],
                KeyBinding.seven => ["NUM7", "7", "Seven"],
                KeyBinding.eight => ["NUM8", "8", "Eight"],
                KeyBinding.nine => ["NUM9", "9", "Nine"],
                KeyBinding.W when !classicMode => ["Up", "W"],
                KeyBinding.S when !classicMode => ["Down", "S"],
                KeyBinding.A => ["Left", "A"],
                KeyBinding.D => ["Right", "D"],
                KeyBinding.up => ["Up"],
                KeyBinding.down => ["Down"],
                KeyBinding.enter => ["Enter"],
                KeyBinding.delete => ["Delete"],
                KeyBinding.option1 => ["Option1"],
                KeyBinding.option2 => ["Option2"],
                KeyBinding.option3 => ["Option3"],
                KeyBinding.option4 => ["Option4"],
                _ => [key.ToString()]
            };

            string[] enumNames = Enum.GetNames(enumType);
            foreach (string candidate in candidates)
            {
                foreach (string existing in enumNames)
                {
                    if (string.Equals(existing, candidate, StringComparison.OrdinalIgnoreCase))
                    {
                        enumValue = Enum.Parse(enumType, existing);
                        return true;
                    }
                }
            }

            enumValue = null;
            return false;
        }
    }
}
