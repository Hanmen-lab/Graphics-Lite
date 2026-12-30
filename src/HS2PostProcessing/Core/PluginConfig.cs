using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Configuration;
using UnityEngine;

namespace HS2PostProcessing.Core
{
    /// <summary>
    /// What ConfigurationManager (F1) reads from an entry's tags. It finds the class by its name and
    /// copies the fields it knows, so only the ones used here are declared.
    /// </summary>
    internal sealed class ConfigurationManagerAttributes
    {
        public bool? Browsable;
        public bool? IsAdvanced;
    }

    /// <summary>
    /// The config 3.0.0 kept in a file of its own, HS2PostProcessing.cfg, under its own names. The
    /// plugin now uses Graphics' file (ore.graphics.cfg) and Graphics' names, and what the former file
    /// held is carried over once: each entry takes its former value as it is bound, then the file is
    /// set aside.
    /// </summary>
    internal sealed class FormerConfig
    {
        private readonly Dictionary<string, string> _values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> _files = new List<string>();

        /// <param name="paths">The former files, newest first: the first one found is the one read.</param>
        public FormerConfig(params string[] paths)
        {
            foreach (string path in paths)
            {
                if (File.Exists(path) == false)
                    continue;
                if (_files.Count == 0)
                    Read(path);
                _files.Add(path);
            }
        }

        public bool Any => _files.Count > 0;

        /// <summary>A former value as the file wrote it, or null.</summary>
        public string Text(string section, string key)
        {
            string text;
            return _values.TryGetValue(section + "|" + key, out text) ? text : null;
        }

        /// <summary>Gives an entry the value its former name held, when there was one.</summary>
        public ConfigEntry<T> Carry<T>(ConfigEntry<T> entry, string section, string key)
        {
            string text = Text(section, key);
            if (text != null)
                entry.SetSerializedValue(text);
            return entry;
        }

        /// <summary>Renames the former files, so they are carried over once and can still be looked at.</summary>
        public void SetAside()
        {
            foreach (string path in _files)
            {
                try
                {
                    string aside = path + ".old";
                    if (File.Exists(aside))
                        File.Delete(aside);
                    File.Move(path, aside);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    Plugin.Logger.LogWarning("Could not set " + path + " aside, so it is read again at the next start: " + e.Message);
                }
            }
            _files.Clear();
        }

        private void Read(string path)
        {
            try
            {
                string section = "";
                foreach (string raw in File.ReadAllLines(path))
                {
                    string line = raw.Trim();
                    if (line.StartsWith("#"))
                        continue;
                    if (line.StartsWith("[") && line.EndsWith("]"))
                    {
                        section = line.Substring(1, line.Length - 2);
                        continue;
                    }
                    int eq = line.IndexOf('=');
                    if (eq > 0)
                        _values[section + "|" + line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
                }
            }
            catch (IOException)
            {
                // Nothing to carry over then.
            }
        }
    }

    /// <summary>
    /// A param kept in config (see <see cref="Module.InConfig"/>) as an entry of its own type, so F1
    /// shows a tick box, a slider, a list or a colour for it. The two follow each other: the window
    /// writes the entry, and an edit made in F1 reaches the param.
    /// </summary>
    internal static class ParamConfig
    {
        /// <param name="former">The param's text in the former config (see <see cref="FormerConfig"/>), or null.</param>
        public static void Bind(ConfigFile file, string section, string key, Param param, string former)
        {
            var definition = new ConfigDefinition(section, key);
            object tags = param.Advanced ? new ConfigurationManagerAttributes { IsAdvanced = true } : null;
            Func<AcceptableValueBase, ConfigDescription> describe = range =>
                new ConfigDescription(param.Tooltip ?? param.Label, range, tags == null ? new object[0] : new[] { tags });

            var flag = param as BoolParam;
            var number = param as FloatParam;
            var colour = param as ColorParam;
            if (flag != null)
                Link(file.Bind(definition, flag.Default, describe(null)), param, former, () => flag.Value, v => flag.Value = v);
            else if (number != null && number.Format == "0")
                Link(file.Bind(definition, Mathf.RoundToInt(number.Default), describe(new AcceptableValueRange<int>(Mathf.RoundToInt(number.Min), Mathf.RoundToInt(number.Max)))),
                    param, former, () => Mathf.RoundToInt(number.Value), v => number.Value = v);
            else if (number != null)
                Link(file.Bind(definition, number.Default, describe(new AcceptableValueRange<float>(number.Min, number.Max))),
                    param, former, () => number.Value, v => number.Value = v);
            else if (colour != null)
                Link(file.Bind(definition, colour.Default, describe(null)), param, former, () => colour.Value, v => colour.Value = v);
            else if (param is IEnumParam)
                // ChoiceParam<T>: the entry is of the enum itself, which only a generic call can ask for.
                typeof(ParamConfig).GetMethod(nameof(BindChoice), BindingFlags.NonPublic | BindingFlags.Static)
                    .MakeGenericMethod(param.GetType().GetGenericArguments()[0])
                    .Invoke(null, new object[] { file, definition, describe(null), param, former });
            else
                Link(file.Bind(definition, param.Write(), describe(null)), param, former, param.Write, param.Read);
        }

        private static void BindChoice<T>(ConfigFile file, ConfigDefinition definition, ConfigDescription description, ChoiceParam<T> param, string former)
            where T : struct
        {
            Link(file.Bind(definition, param.Default, description), param, former, () => param.Value, v => param.Value = v);
        }

        private static void Link<T>(ConfigEntry<T> entry, Param param, string former, Func<T> get, Action<T> set)
        {
            // One or the other: a theme fills the colours bound after it, and giving those the entry's
            // value first would count as changing them by hand.
            if (former != null)
                param.Read(former);
            else
                set(entry.Value);
            // What the param made of it: clamped to its range, or the former value.
            entry.Value = get();
            param.Changed += () => entry.Value = get();
            entry.SettingChanged += (s, e) => set(entry.Value);
        }
    }
}
