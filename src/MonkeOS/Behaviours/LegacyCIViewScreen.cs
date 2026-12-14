using BepInEx.Bootstrap;
using GorillaComputer.Models;
using GorillaComputer.Tools;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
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
        private MethodInfo _onShowMethod;
        private MethodInfo _onKeyMethod;
        private MethodInfo _updateScreenMethod;
        private MethodInfo _getViewTextMethod;
        private PropertyInfo _textProperty;
        private Type _keyEnumType;
        private string _cachedText = "";
        private bool _initialized;

        public override string Title => _entryName;
        public override string Summary => "[UP/DOWN/0-9/A-Z] Input | [ENTER] Select | [OPT 1-3] Actions";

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
                        object entryObj = Activator.CreateInstance(type);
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
                _viewInstance = Activator.CreateInstance(_viewType);
                if (_viewInstance == null) return;

                const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

                _onShowMethod = _viewType.GetMethod("OnShow", flags)
                             ?? _viewType.GetMethod("OnViewShown", flags);

                _onKeyMethod = _viewType.GetMethod("OnKeyPressed", flags)
                            ?? _viewType.GetMethod("OnButtonPressed", flags);

                if (_onKeyMethod != null)
                {
                    var parms = _onKeyMethod.GetParameters();
                    if (parms.Length == 1 && parms[0].ParameterType.IsEnum)
                        _keyEnumType = parms[0].ParameterType;
                }

                _updateScreenMethod = _viewType.GetMethod("UpdateViewScreen", flags)
                                   ?? _viewType.GetMethod("Redraw", flags);

                _getViewTextMethod = _viewType.GetMethod("GetViewText", flags);
                _textProperty = _viewType.GetProperty("Text", flags);

                if (_viewInstance is INotifyPropertyChanged notify)
                {
                    notify.PropertyChanged += (_, e) =>
                    {
                        if (string.IsNullOrEmpty(e?.PropertyName) || e.PropertyName == "Text")
                        {
                            RefreshCachedText();
                            if (enabled) UpdateScreen(_cachedText);
                        }
                    };
                }
            }
            catch (Exception ex)
            {
                Logging.Error($"[LegacyCIViewScreen] Failed initializing {_viewType.FullName}: {ex.Message}");
                _cachedText = $"<color=red>Failed to load {_entryName}: {ex.Message}</color>";
            }
        }

        public override void OnScreenShow()
        {
            EnsureViewInitialized();
            if (_viewInstance == null) return;

            try
            {
                if (_onShowMethod != null)
                {
                    var parms = _onShowMethod.GetParameters();
                    if (parms.Length == 1)
                        _onShowMethod.Invoke(_viewInstance, [Array.Empty<object>()]);
                    else if (parms.Length == 0)
                        _onShowMethod.Invoke(_viewInstance, null);
                }

                _updateScreenMethod?.Invoke(_viewInstance, null);
                RefreshCachedText();
            }
            catch (Exception ex)
            {
                Logging.Error($"[LegacyCIViewScreen] OnScreenShow error in {_entryName}: {ex.Message}");
                _cachedText = $"<color=red>Error in {_entryName}: {ex.Message}</color>";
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
                Logging.Error($"[LegacyCIViewScreen] Key {key} error in {_entryName}: {ex.Message}");
                _cachedText = $"<color=red>Error: {ex.Message}</color>";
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
                KeyBinding.up => ["Up"],
                KeyBinding.down => ["Down"],
                KeyBinding.enter => ["Enter"],
                KeyBinding.delete => ["Delete"],
                KeyBinding.option1 => ["Option1"],
                KeyBinding.option2 => ["Option2"],
                KeyBinding.option3 => ["Option3"],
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
