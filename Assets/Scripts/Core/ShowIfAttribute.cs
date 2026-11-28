using System;
using UnityEngine;

namespace SpartaGame.Core
{
    /// <summary>
    /// 인스펙터에서 지정한 조건 필드(bool, enum, int)가 기대값과 일치할 때만 해당 필드를 표시하는 어트리뷰트.
    /// </summary>
    [AttributeUsage(AttributeTargets.Field, AllowMultiple = false, Inherited = true)]
    public sealed class ShowIfAttribute : PropertyAttribute
    {
        public string ConditionField { get; }
        public object ExpectedValue { get; }

        public ShowIfAttribute(string conditionField, bool expectedBool = true)
        {
            ConditionField = conditionField;
            ExpectedValue = expectedBool;
        }

        public ShowIfAttribute(string conditionField, object expectedValue)
        {
            ConditionField = conditionField;
            ExpectedValue = expectedValue;
        }
    }
}
