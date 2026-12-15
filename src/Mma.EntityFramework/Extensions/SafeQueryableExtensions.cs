using System.Globalization;
using System.Linq.Expressions;
using System.Reflection;
using Mma.Core.Models;

namespace Mma.EntityFramework.Extensions;

public static class SafeQueryableExtensions
{
    private static readonly MethodInfo StringContainsMethod =
        typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;
    private static readonly MethodInfo StringStartsWithMethod =
        typeof(string).GetMethod(nameof(string.StartsWith), [typeof(string)])!;

    public static Result<IQueryable<T>> ApplySafeFilters<T>(
        this IQueryable<T> query,
        IEnumerable<FilterClause>? filters,
        IReadOnlySet<string> allowedFields)
    {
        if (filters is null)
        {
            return Result.Success(query);
        }

        var current = query;
        var param = Expression.Parameter(typeof(T), "e");

        foreach (var clause in filters)
        {
            if (string.IsNullOrWhiteSpace(clause.Field) || !allowedFields.Contains(clause.Field))
            {
                return Result.Failure<IQueryable<T>>(
                    Error.Problem("Filter.FieldNotAllowed", $"Filtering on field '{clause.Field}' is not allowed."));
            }

            var prop = typeof(T).GetProperty(clause.Field, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
            if (prop is null)
            {
                return Result.Failure<IQueryable<T>>(
                    Error.Problem("Filter.UnknownField", $"Property '{clause.Field}' was not found on '{typeof(T).Name}'."));
            }

            var member = Expression.Property(param, prop);
            var targetType = Nullable.GetUnderlyingType(prop.PropertyType) ?? prop.PropertyType;

            object? typedValue;
            try
            {
                typedValue = ConvertValue(clause.Value, targetType);
            }
            catch
            {
                return Result.Failure<IQueryable<T>>(
                    Error.Problem("Filter.InvalidValue", $"Value '{clause.Value}' is invalid for field '{clause.Field}' ({targetType.Name})."));
            }

            var constant = Expression.Constant(typedValue, prop.PropertyType);
            var op = (clause.Operator ?? "eq").Trim().ToLowerInvariant();

            Expression? comparison = op switch
            {
                "eq" => Expression.Equal(member, constant),
                "neq" => Expression.NotEqual(member, constant),
                "gt" => Expression.GreaterThan(member, constant),
                "gte" => Expression.GreaterThanOrEqual(member, constant),
                "lt" => Expression.LessThan(member, constant),
                "lte" => Expression.LessThanOrEqual(member, constant),
                "contains" when targetType == typeof(string) =>
                    Expression.AndAlso(
                        Expression.NotEqual(member, Expression.Constant(null, typeof(string))),
                        Expression.Call(member, StringContainsMethod, Expression.Constant(clause.Value ?? string.Empty, typeof(string)))),
                "startswith" when targetType == typeof(string) =>
                    Expression.AndAlso(
                        Expression.NotEqual(member, Expression.Constant(null, typeof(string))),
                        Expression.Call(member, StringStartsWithMethod, Expression.Constant(clause.Value ?? string.Empty, typeof(string)))),
                _ => null
            };

            if (comparison is null)
            {
                return Result.Failure<IQueryable<T>>(
                    Error.Problem("Filter.UnsupportedOperator", $"Operator '{clause.Operator}' is not supported for field '{clause.Field}'."));
            }

            var lambda = Expression.Lambda<Func<T, bool>>(comparison, param);
            current = current.Where(lambda);
        }

        return Result.Success(current);
    }

    public static Result<IQueryable<T>> ApplySafeOrderBy<T>(
        this IQueryable<T> query,
        string? field,
        bool descending,
        IReadOnlySet<string> allowedFields)
    {
        if (string.IsNullOrWhiteSpace(field))
        {
            return Result.Success(query);
        }

        if (!allowedFields.Contains(field))
        {
            return Result.Failure<IQueryable<T>>(
                Error.Problem("OrderBy.FieldNotAllowed", $"Sorting on field '{field}' is not allowed."));
        }

        var prop = typeof(T).GetProperty(field, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
        if (prop is null)
        {
            return Result.Failure<IQueryable<T>>(
                Error.Problem("OrderBy.UnknownField", $"Property '{field}' was not found on '{typeof(T).Name}'."));
        }

        var param = Expression.Parameter(typeof(T), "e");
        var member = Expression.Property(param, prop);
        var lambda = Expression.Lambda(member, param);

        var methodName = descending ? nameof(Queryable.OrderByDescending) : nameof(Queryable.OrderBy);
        var call = Expression.Call(
            typeof(Queryable),
            methodName,
            [typeof(T), prop.PropertyType],
            query.Expression,
            Expression.Quote(lambda));

        return Result.Success(query.Provider.CreateQuery<T>(call));
    }

    private static object? ConvertValue(string? raw, Type targetType)
    {
        if (raw is null) return null;
        if (targetType == typeof(string)) return raw;
        if (targetType == typeof(Guid)) return Guid.Parse(raw);
        if (targetType == typeof(DateTime)) return DateTime.Parse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        if (targetType == typeof(bool)) return bool.Parse(raw);
        if (targetType.IsEnum) return Enum.Parse(targetType, raw, ignoreCase: true);
        return Convert.ChangeType(raw, targetType, CultureInfo.InvariantCulture);
    }
}
