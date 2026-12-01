using MediatR;
using MiseEnPlace.Application.Sessions.Dtos;

namespace MiseEnPlace.Application.Sessions.Commands.StartSessionStep;

public sealed record StartSessionStepCommand(Guid SessionId, Guid StepId) : IRequest<ScheduledStepDto>;
