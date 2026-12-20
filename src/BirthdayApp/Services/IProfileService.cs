using BirthdayApp.DTO;

namespace BirthdayApp.Services
{
    public interface IProfileService
    {
        // the caller's own profile; throws NotFoundException when the user no longer exists
        Task<MeDTO> GetAsync(string userId);
        // sets the caller's names and birthday and returns the new profile; throws NotFoundException when the user no longer exists
        Task<MeDTO> UpdateAsync(string userId, UpdateProfileDTO profileDTO);
    }
}
