using CivicAssist.Api.Domain;
using CivicAssist.Api.Services;

namespace CivicAssist.Api.Tests.Unit;

public class RequestWorkflowTests
{
    [Theory]
    [InlineData(RequestStatus.Open, RequestStatus.InProgress)]
    [InlineData(RequestStatus.Open, RequestStatus.Resolved)]
    [InlineData(RequestStatus.Assigned, RequestStatus.InProgress)]
    [InlineData(RequestStatus.InProgress, RequestStatus.Resolved)]
    [InlineData(RequestStatus.Resolved, RequestStatus.InProgress)] // reopen
    [InlineData(RequestStatus.Resolved, RequestStatus.Closed)]
    public void Allows_valid_transitions(RequestStatus from, RequestStatus to) =>
        Assert.True(RequestWorkflow.CanTransition(from, to));

    [Theory]
    [InlineData(RequestStatus.Open, RequestStatus.Assigned)] // only via the assign endpoint
    [InlineData(RequestStatus.InProgress, RequestStatus.Open)]
    [InlineData(RequestStatus.Closed, RequestStatus.InProgress)] // closed is final
    [InlineData(RequestStatus.Closed, RequestStatus.Open)]
    [InlineData(RequestStatus.Resolved, RequestStatus.Open)]
    public void Rejects_invalid_transitions(RequestStatus from, RequestStatus to) =>
        Assert.False(RequestWorkflow.CanTransition(from, to));
}
