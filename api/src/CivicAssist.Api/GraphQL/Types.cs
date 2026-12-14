using CivicAssist.Api.Domain;
using HotChocolate.Data.Filters;
using HotChocolate.Data.Sorting;
using HotChocolate.Types.Descriptors;

namespace CivicAssist.Api.GraphQL;

/// <summary>Never expose password hashes through the graph.</summary>
public sealed class UserType : ObjectType<User>
{
    protected override void Configure(IObjectTypeDescriptor<User> descriptor)
    {
        descriptor.Name("User");
        descriptor.Ignore(u => u.PasswordHash);
    }
}

public sealed class ServiceRequestType : ObjectType<ServiceRequest>
{
    protected override void Configure(IObjectTypeDescriptor<ServiceRequest> descriptor)
    {
        descriptor.Name("ServiceRequest");
        descriptor.Ignore(r => r.RowVersion);
    }
}

/// <summary>Only these fields can be used in 'where'. Everything else is rejected by schema validation.</summary>
public sealed class ServiceRequestFilterType : FilterInputType<ServiceRequest>
{
    protected override void Configure(IFilterInputTypeDescriptor<ServiceRequest> descriptor)
    {
        descriptor.Name("ServiceRequestFilterInput");
        descriptor.BindFieldsExplicitly();
        descriptor.Field(r => r.Id);
        descriptor.Field(r => r.Title);
        descriptor.Field(r => r.Location);
        descriptor.Field(r => r.Status);
        descriptor.Field(r => r.Priority);
        descriptor.Field(r => r.TriageStatus);
        descriptor.Field(r => r.CategoryId);
        descriptor.Field(r => r.DepartmentId);
        descriptor.Field(r => r.AssignedToUserId);
        descriptor.Field(r => r.CitizenId);
        descriptor.Field(r => r.CreatedAt);
    }
}

/// <summary>Sortable columns. (Priority is stored as text, so an alphabetical sort would be misleading.)</summary>
public sealed class ServiceRequestSortType : SortInputType<ServiceRequest>
{
    protected override void Configure(ISortInputTypeDescriptor<ServiceRequest> descriptor)
    {
        descriptor.Name("ServiceRequestSortInput");
        descriptor.BindFieldsExplicitly();
        descriptor.Field(r => r.Id);
        descriptor.Field(r => r.Title);
        descriptor.Field(r => r.Status);
        descriptor.Field(r => r.CreatedAt);
        descriptor.Field(r => r.UpdatedAt);
    }
}

/// <summary>Keep enum values as written in C# ('InProgress'), matching the REST API, instead of 'IN_PROGRESS'.</summary>
public sealed class CivicNamingConventions : DefaultNamingConventions
{
    public override string GetEnumValueName(object value) => value.ToString()!;
}
