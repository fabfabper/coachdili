namespace CoachDili.Domain.Abstractions;

/// <summary>Collects per-field error codes (camelCase paths) and turns them into a <see cref="ValidationError"/>.</summary>
public sealed class FieldErrors
{
    private readonly Dictionary<string, List<string>> _errors = [];
    private readonly string _prefix;

    /// <param name="prefix">Prepended to every field, e.g. <c>scheduling</c> → <c>scheduling.bufferMinutes</c>.</param>
    public FieldErrors(string prefix = "")
    {
        _prefix = prefix;
    }

    public bool HasErrors => _errors.Count > 0;

    public FieldErrors Add(string field, string code)
    {
        var path = _prefix.Length == 0 ? field : $"{_prefix}.{field}";
        if (!_errors.TryGetValue(path, out var codes))
        {
            _errors[path] = codes = [];
        }

        if (!codes.Contains(code))
        {
            codes.Add(code);
        }

        return this;
    }

    /// <summary>Adds <paramref name="code"/> unless <paramref name="isValid"/>.</summary>
    public FieldErrors Require(bool isValid, string field, string code) => isValid ? this : Add(field, code);

    /// <summary>Takes over the errors of a failed result (other error types are ignored).</summary>
    public FieldErrors Merge(Result result)
    {
        if (result is { IsFailure: true, Error: ValidationError validation })
        {
            foreach (var (field, codes) in validation.Errors)
            {
                foreach (var code in codes)
                {
                    if (!_errors.TryGetValue(field, out var existing))
                    {
                        _errors[field] = existing = [];
                    }

                    if (!existing.Contains(code))
                    {
                        existing.Add(code);
                    }
                }
            }
        }

        return this;
    }

    public ValidationError ToError() => new(_errors.ToDictionary(e => e.Key, e => e.Value.ToArray()));
}
