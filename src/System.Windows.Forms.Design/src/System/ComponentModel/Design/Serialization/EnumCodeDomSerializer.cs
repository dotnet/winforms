// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.CodeDom;
using System.Globalization;

namespace System.ComponentModel.Design.Serialization;

/// <summary>
///  Code model serializer for enum types.
/// </summary>
internal class EnumCodeDomSerializer : CodeDomSerializer
{
    private static EnumCodeDomSerializer? s_defaultSerializer;

    /// <summary>
    ///  Retrieves a default static instance of this serializer.
    /// </summary>
    internal static new EnumCodeDomSerializer Default => s_defaultSerializer ??= new EnumCodeDomSerializer();

    /// <summary>
    ///  Serializes enum values as named fields where possible and as numeric casts for unnamed values.
    /// </summary>
    public override object Serialize(IDesignerSerializationManager manager, object? value)
    {
        if (value is not Enum enumValue)
        {
            Debug.Fail("Enum serializer called for non-enum object.");
            return null!;
        }

        bool needCast;
        Enum[] values;
        TypeConverter? converter = TypeDescriptor.GetConverter(enumValue);
        if (converter is not null && converter.CanConvertTo(typeof(Enum[])))
        {
            values = (Enum[])converter.ConvertTo(enumValue, typeof(Enum[]))!;
            needCast = values.Length > 1;
        }
        else
        {
            values = [enumValue];
            needCast = true;
        }

        Type enumType = enumValue.GetType();
        CodeTypeReferenceExpression enumReference = new(enumType);
        CodeExpression? expression = null;

        foreach (Enum term in values)
        {
            // Keep the formatter's choice of field when a value has multiple names.
            CodeExpression termExpression = Enum.IsDefined(enumType, term)
                ? new CodeFieldReferenceExpression(enumReference, term.ToString())
                : CreateNumericCast(enumType, term);

            expression = expression is null
                ? termExpression
                : new CodeBinaryOperatorExpression(expression, CodeBinaryOperatorType.BitwiseOr, termExpression);
        }

        // An unnamed zero can produce no terms.
        if (expression is null)
        {
            return CreateNumericCast(enumType, enumValue);
        }

        return needCast && expression is not CodeCastExpression
            ? new CodeCastExpression(enumType, expression)
            : expression;
    }

    private static CodeCastExpression CreateNumericCast(Type enumType, Enum value)
    {
        object underlyingValue = Convert.ChangeType(value, enumType.GetEnumUnderlyingType(), CultureInfo.InvariantCulture);
        return new CodeCastExpression(enumType, PrimitiveCodeDomSerializer.CreateNumericLiteral(underlyingValue));
    }
}
