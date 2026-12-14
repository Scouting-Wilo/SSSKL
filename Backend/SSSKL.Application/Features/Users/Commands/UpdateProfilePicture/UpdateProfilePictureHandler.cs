using Mediator;
using Microsoft.AspNetCore.Identity;
using SSSKL.Contracts.Agents;
using SSSKL.Contracts.Repositories;
using SSSKL.Domain.Entities;
using SSSKL.Domain.Exceptions;

namespace SSSKL.Application.Features.Users.Commands.UpdateProfilePicture;

internal sealed class UpdateProfilePictureHandler(
    IApplicationUserRepository applicationUserRepository,
    UserManager<ApplicationUser> userManager,
    IUserImageRepository userImageRepository,
    IBlobStorageAgent blobAgent) : IRequestHandler<UpdateProfilePictureCommand>
{
    public async ValueTask<Unit> Handle(UpdateProfilePictureCommand request, CancellationToken cancellationToken)
    {
        var existing = await request.User.Resolve(applicationUserRepository);
        var user = await userManager.FindByIdAsync(existing.Id)
                   ?? throw new NotFoundException("User not found");

        await using var png = await ProfilePictures.EncodeAsync(request.Image, cancellationToken);
        await ProfilePictures.Replace(user, png, userImageRepository, blobAgent, userManager);

        return Unit.Value;
    }
}
