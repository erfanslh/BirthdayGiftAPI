using AutoMapper;
using BirthdayApp.DTO;
using BirthdayApp.Exceptions;
using BirthdayApp.Model;
using Microsoft.AspNetCore.Identity;

namespace BirthdayApp.Services
{
    /// <summary>The signed-in user's own profile: read it, and complete or change it.</summary>
    public class ProfileService : IProfileService
    {
        private const string UserNotFound = "User not found.";

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IMapper _mapper;

        public ProfileService(UserManager<ApplicationUser> userManager, IMapper mapper)
        {
            _userManager = userManager;
            _mapper = mapper;
        }

        public async Task<MeDTO> GetAsync(string userId)
        {
            var user = await FindAsync(userId);
            return _mapper.Map<MeDTO>(user);
        }

        public async Task<MeDTO> UpdateAsync(string userId, UpdateProfileDTO profileDTO)
        {
            var user = await FindAsync(userId);
            _mapper.Map(profileDTO, user);

            // Identity's own save (checks the concurrency stamp, so two parallel updates can't silently overwrite each other).
            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                throw new ValidationFailedException(result.Errors
                    .GroupBy(e => e.Code)
                    .ToDictionary(g => g.Key, g => g.Select(e => e.Description).ToArray()));
            }

            return _mapper.Map<MeDTO>(user);
        }

        // A valid JWT can outlive its user (account deleted), so a missing user is a 404, not a crash.
        private async Task<ApplicationUser> FindAsync(string userId) =>
            await _userManager.FindByIdAsync(userId) ?? throw new NotFoundException(UserNotFound);
    }
}
