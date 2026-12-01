using MediatR;
using MiseEnPlace.Application.Sessions.Dtos;

namespace MiseEnPlace.Application.Sessions.Commands.CompleteSessionStep;

public sealed record CompleteSessionStepCommand(Guid SessionId, Guid StepId) : IRequest<ScheduledStepDto>;
