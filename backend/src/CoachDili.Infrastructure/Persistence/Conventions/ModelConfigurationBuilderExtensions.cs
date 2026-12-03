using System.Reflection;
using CoachDili.Domain.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace CoachDili.Infrastructure.Persistence.Conventions;

internal static class ModelConfigurationBuilderExtensions
{
    /// <summary>Maps every <see cref="IStronglyTypedId{TSelf}"/> in <paramref name="assembly"/> (and its nullable form) to <c>uuid</c>.</summary>
    public static ModelConfigurationBuilder AddStronglyTypedIdConversions(this ModelConfigurationBuilder builder, Assembly assembly)
    {
        var idTypes = assembly.GetTypes().Where(type =>
            type.IsValueType &&
            type.GetInterfaces().Any(i =>
                i.IsGenericType &&
                i.GetGenericTypeDefinition() == typeof(IStronglyTypedId<>) &&
                i.GenericTypeArguments[0] == type));

        foreach (var idType in idTypes)
        {
            builder.Properties(idType).HaveConversion(typeof(StronglyTypedIdConverter<>).MakeGenericType(idType));
        }

        return builder;
    }
}
