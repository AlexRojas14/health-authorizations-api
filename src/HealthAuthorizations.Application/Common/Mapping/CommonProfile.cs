using AutoMapper;
using HealthAuthorizations.Domain.ValueObjects;

namespace HealthAuthorizations.Application.Common.Mapping;

/// <summary>Value objects are exposed as plain numbers in the API contracts.</summary>
internal sealed class CommonProfile : Profile
{
    public CommonProfile()
    {
        CreateMap<Money, decimal>().ConvertUsing(money => money.Value);
        CreateMap<Percentage, decimal>().ConvertUsing(percentage => percentage.Value);
    }
}
