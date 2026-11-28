using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using GameArch.Data;
using UnityEngine;

namespace GameArch.Editor
{
    /// <summary>
    /// Converts Excel row dictionaries into strongly-typed C# record/class arrays via constructor binding.
    /// Supports pluggable primary-key attribute detection (works for both GameArch.Core and MasterMemory).
    /// </summary>
    public static class TableConverter
    {
        private const char ArraySplitChar = '/';
        private static readonly Dictionary<Type, ConstructorInfo> s_CtorCache = new();
        private static readonly Dictionary<Type, ParameterInfo[]> s_ParamCache = new();

        public static T[] ConvertTableTo<T>(
            IEnumerable<IDictionary<string, object>> table,
            Func<PropertyInfo, bool> isPrimaryKeyPredicate = null)
        {
            return (T[])ConvertTableTo(typeof(T), table, isPrimaryKeyPredicate);
        }

        public static Array ConvertTableTo(
            Type targetType,
            IEnumerable<IDictionary<string, object>> table,
            Func<PropertyInfo, bool> isPrimaryKeyPredicate = null)
        {
            if (targetType == null) throw new ArgumentNullException(nameof(targetType));
            if (table == null) return Array.CreateInstance(targetType, 0);

            isPrimaryKeyPredicate ??= DefaultPrimaryKeyCheck;

            var ctor = GetCachedConstructor(targetType);
            var parameters = GetCachedParameters(targetType);
            var pkProperties = targetType
                .GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance)
                .Where(isPrimaryKeyPredicate)
                .ToArray();

            var results = new List<object>();

            foreach (var originalRow in table)
            {
                if (originalRow == null) continue;
                var row = new Dictionary<string, object>(originalRow, StringComparer.OrdinalIgnoreCase);

                bool validPrimaryKey = true;
                for (int i = 0; i < pkProperties.Length; i++)
                {
                    var pkProp = pkProperties[i];
                    if (!row.TryGetValue(pkProp.Name, out var pkVal) || !IsValidPrimaryKeyValue(pkVal, pkProp.PropertyType))
                    {
                        validPrimaryKey = false;
                        break;
                    }
                }

                if (!validPrimaryKey)
                    continue;

                var args = new object[parameters.Length];
                for (int i = 0; i < parameters.Length; i++)
                {
                    var p = parameters[i];
                    args[i] = IsSimpleType(p.ParameterType)
                        ? GetValueFromRow(row, p.Name, p.ParameterType)
                        : ConvertComplexType(p.ParameterType, row, p.Name);
                }

                results.Add(ctor.Invoke(args));
            }

            var typedArray = Array.CreateInstance(targetType, results.Count);
            for (int i = 0; i < results.Count; i++)
            {
                typedArray.SetValue(results[i], i);
            }
            return typedArray;
        }

        private static bool DefaultPrimaryKeyCheck(PropertyInfo p)
            => p.GetCustomAttribute<TablePrimaryKeyAttribute>() != null;

        private static object ConvertComplexType(Type targetType, IDictionary<string, object> row, string prefix)
        {
            var ctor = GetCachedConstructor(targetType);
            var parameters = GetCachedParameters(targetType);
            var args = new object[parameters.Length];

            for (int i = 0; i < parameters.Length; i++)
            {
                var p = parameters[i];
                string fullName = $"{prefix}.{p.Name}";
                args[i] = IsSimpleType(p.ParameterType)
                    ? GetValueFromRow(row, fullName, p.ParameterType)
                    : ConvertComplexType(p.ParameterType, row, fullName);
            }

            return ctor.Invoke(args);
        }

        private static object GetValueFromRow(IDictionary<string, object> row, string colName, Type targetType)
        {
            return row.TryGetValue(colName, out var value)
                ? ConvertValue(value, targetType)
                : GetDefault(targetType);
        }

        private static bool IsSimpleType(Type type)
        {
            var underlying = Nullable.GetUnderlyingType(type);
            if (underlying != null) type = underlying;

            if (type.IsArray) return IsSimpleType(type.GetElementType());

            return type.IsPrimitive
                   || type.IsEnum
                   || type == typeof(string)
                   || type == typeof(decimal)
                   || type == typeof(DateTime)
                   || type == typeof(Vector2)
                   || type == typeof(Vector3);
        }

        private static object ConvertValue(object value, Type targetType)
        {
            if (value == null || targetType == null)
                return GetDefault(targetType);

            var underlyingType = Nullable.GetUnderlyingType(targetType);
            if (underlyingType != null)
            {
                string raw = value.ToString()?.Trim();
                if (string.IsNullOrEmpty(raw) || string.Equals(raw, "null", StringComparison.OrdinalIgnoreCase))
                    return null;
                return ConvertValue(value, underlyingType);
            }

            string strValue = value.ToString()?.Trim() ?? string.Empty;
            if (string.Equals(strValue, "null", StringComparison.OrdinalIgnoreCase))
                strValue = string.Empty;

            try
            {
                if (targetType.IsArray)
                {
                    var elementType = targetType.GetElementType();
                    if (string.IsNullOrEmpty(strValue))
                        return Array.CreateInstance(elementType, 0);

                    var tokens = strValue.Split(ArraySplitChar, StringSplitOptions.RemoveEmptyEntries);
                    var arr = Array.CreateInstance(elementType, tokens.Length);
                    for (int i = 0; i < tokens.Length; i++)
                    {
                        arr.SetValue(ConvertValue(tokens[i], elementType), i);
                    }
                    return arr;
                }

                if (targetType == typeof(Vector3))
                    return TryParseVector3(strValue, out var v3) ? v3 : default;

                if (targetType == typeof(Vector2))
                    return TryParseVector2(strValue, out var v2) ? v2 : default;

                if (targetType == typeof(string))
                    return strValue;

                if (targetType == typeof(int))
                {
                    if (int.TryParse(strValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i)) return i;
                    if (double.TryParse(strValue, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return (int)d;
                    return 0;
                }

                if (targetType == typeof(long))
                {
                    if (long.TryParse(strValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out long l)) return l;
                    if (double.TryParse(strValue, NumberStyles.Float, CultureInfo.InvariantCulture, out double d)) return (long)d;
                    return 0L;
                }

                if (targetType == typeof(float))
                    return float.TryParse(strValue, NumberStyles.Float, CultureInfo.InvariantCulture, out float f) ? f : 0f;

                if (targetType == typeof(double))
                    return double.TryParse(strValue, NumberStyles.Float, CultureInfo.InvariantCulture, out double dVal) ? dVal : 0d;

                if (targetType == typeof(bool))
                {
                    if (bool.TryParse(strValue, out bool b)) return b;
                    return strValue.ToLowerInvariant() switch
                    {
                        "1" or "yes" or "on" => true,
                        "0" or "no" or "off" => false,
                        _ => false
                    };
                }

                if (targetType.IsEnum)
                    return Enum.TryParse(targetType, strValue, true, out var enumVal) ? enumVal : GetDefault(targetType);

                return Convert.ChangeType(value, targetType, CultureInfo.InvariantCulture);
            }
            catch
            {
                return GetDefault(targetType);
            }
        }

        private static object GetDefault(Type type) =>
            type == null ? null :
            type.IsValueType ? Activator.CreateInstance(type) :
            type == typeof(string) ? string.Empty : null;

        public static bool TryParseVector3(string input, out Vector3 vector3)
        {
            vector3 = default;
            if (string.IsNullOrWhiteSpace(input)) return false;

            var match = Regex.Match(input, @"Vector3\s*\(([^,]+),([^,]+),([^)]+)\)");
            if (match.Success &&
                float.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float x) &&
                float.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float y) &&
                float.TryParse(match.Groups[3].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float z))
            {
                vector3 = new Vector3(x, y, z);
                return true;
            }

            var parts = input.Split(',');
            if (parts.Length == 3 &&
                float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) &&
                float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y) &&
                float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out z))
            {
                vector3 = new Vector3(x, y, z);
                return true;
            }

            return false;
        }

        public static bool TryParseVector2(string input, out Vector2 vector2)
        {
            vector2 = default;
            if (string.IsNullOrWhiteSpace(input)) return false;

            var match = Regex.Match(input, @"Vector2\s*\(([^,]+),([^)]+)\)");
            if (match.Success &&
                float.TryParse(match.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float x) &&
                float.TryParse(match.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out float y))
            {
                vector2 = new Vector2(x, y);
                return true;
            }

            var parts = input.Split(',');
            if (parts.Length == 2 &&
                float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out x) &&
                float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out y))
            {
                vector2 = new Vector2(x, y);
                return true;
            }

            return false;
        }

        private static ConstructorInfo GetCachedConstructor(Type type)
        {
            if (!s_CtorCache.TryGetValue(type, out var ctor))
            {
                ctor = type.GetConstructors()
                    .OrderByDescending(c => c.GetParameters().Length)
                    .FirstOrDefault()
                    ?? throw new InvalidOperationException($"{type.Name} has no public constructor.");
                s_CtorCache[type] = ctor;
            }
            return ctor;
        }

        private static ParameterInfo[] GetCachedParameters(Type type)
        {
            if (!s_ParamCache.TryGetValue(type, out var parameters))
            {
                parameters = GetCachedConstructor(type).GetParameters();
                s_ParamCache[type] = parameters;
            }
            return parameters;
        }

        private static bool IsValidPrimaryKeyValue(object value, Type targetType)
        {
            if (value == null || targetType == null) return false;
            var underlying = Nullable.GetUnderlyingType(targetType);
            if (underlying != null) return IsValidPrimaryKeyValue(value, underlying);

            string str = value.ToString()?.Trim() ?? string.Empty;
            return !string.IsNullOrWhiteSpace(str) && !string.Equals(str, "null", StringComparison.OrdinalIgnoreCase);
        }
    }
}
