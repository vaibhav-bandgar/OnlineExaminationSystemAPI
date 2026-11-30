using OnlineExaminationSystemAPI.Model.Auth.Dtos;

namespace OnlineExaminationSystemAPI.Model.Auth.user
{
    public interface IUserRepository
    {
        Task<UserDto?> GetByEmailAsync(string email);
        Task<UserDto?> GetByIdAsync(int id);
    }
}
