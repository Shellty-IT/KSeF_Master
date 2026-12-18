using KSeF.Backend.Models.Data;

namespace KSeF.Backend.Repositories;

public interface IUserRepository
{
    Task<User?> GetByIdWithCompanyAsync(int userId);
    Task<User?> GetByEmailAsync(string email);
    Task<bool> EmailExistsAsync(string email);
    Task<User> CreateAsync(User user);
}