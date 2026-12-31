using System.Linq.Expressions;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Warehouse.GenericFiltering;

/// <summary>
/// Extension methods for applying column filters to <see cref="IQueryable{T}"/> sources.
/// </summary>
public static class IQueryableExtensions
{
    private static readonly Regex Clause = new(
        @"\G\((?<path>[\w.]+),(?<op>cn|sw|ew|eq|nq),'(?<value>(?:[^']|(?<=\\)')*?)'\)(?:\z|and(?=\([\w.]+,(?:cn|sw|ew|eq|nq),'(?!\)\z)))",
        RegexOptions.Compiled);

    /// <summary>
    /// Applies a raw filter string to the queryable source.
    /// </summary>
    public static IQueryable<T> ApplyFilter<T>(this IQueryable<T> query, string? rawFilter) where T : class
    {
        if (string.IsNullOrWhiteSpace(rawFilter))
            return query;

        int position = 0;
        while (position < rawFilter.Length)
        {
            Match clause = Clause.Match(rawFilter, position);
            if (!clause.Success)
                throw new FilterException("Incorrect filter syntax.");

            string value = clause.Groups["value"].Value.Replace(@"\'", "'");
            query = query.Where(BuildPredicate<T>(clause.Groups["path"].Value, clause.Groups["op"].Value, value));
            position += clause.Length;
        }

        return query;
    }

    /// <summary>
    /// Builds the predicate of one filter clause.
    /// </summary>
    private static Expression<Func<T, bool>> BuildPredicate<T>(string path, string op, string value)
    {
        ParameterExpression row = Expression.Parameter(typeof(T), "p");
        Expression column = row;
        foreach (string name in path.Split('.'))
        {
            PropertyInfo property = column.Type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase)
                ?? throw new FilterException($"Path '{path}' is not available for type '{typeof(T).Name}'.");
            column = Expression.Property(column, property);
        }

        Type type = Nullable.GetUnderlyingType(column.Type) ?? column.Type;
        if (type != typeof(string) && !type.IsEnum)
            throw new FilterException($"Path '{path}' is neither a text nor an enum column.");

        Expression body = type.IsEnum ? CompareEnum(column, type, op, value) : CompareText(column, op, value);
        return Expression.Lambda<Func<T, bool>>(body, row);
    }

    /// <summary>
    /// Compares a text column with the value.
    /// </summary>
    private static Expression CompareText(Expression column, string op, string value)
    {
        Expression text = Expression.Constant(value);
        return op switch
        {
            "cn" => Expression.Call(column, nameof(string.Contains), Type.EmptyTypes, text),
            "sw" => Expression.Call(column, nameof(string.StartsWith), Type.EmptyTypes, text),
            "ew" => Expression.Call(column, nameof(string.EndsWith), Type.EmptyTypes, text),
            "eq" => Expression.Equal(column, text),
            _ => Expression.NotEqual(column, text)
        };
    }

    /// <summary>
    /// Compares an enum column with every code whose name matches the value.
    /// </summary>
    private static Expression CompareEnum(Expression column, Type type, string op, string value)
    {
        Expression matches = Expression.Constant(false);
        foreach (object code in Enum.GetValues(type))
        {
            string name = code.ToString()!;
            bool isMatch = op switch
            {
                "cn" => name.Contains(value, StringComparison.OrdinalIgnoreCase),
                "sw" => name.StartsWith(value, StringComparison.OrdinalIgnoreCase),
                "ew" => name.EndsWith(value, StringComparison.OrdinalIgnoreCase),
                _ => name.Equals(value, StringComparison.OrdinalIgnoreCase)
            };

            if (isMatch)
                matches = Expression.OrElse(matches, Expression.Equal(column, Expression.Constant(code, column.Type)));
        }

        return op == "nq" ? Expression.Not(matches) : matches;
    }
}
