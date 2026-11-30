using BCrypt.Net;

namespace OnlineExaminationSystemAPI.Auth
{
    public class PasswordHasher
    {
        // Work factor of 12 is a good balance of security vs performance in 2026.
        // Higher = more secure but slower. Adjust based on your server's CPU.
        private const int WorkFactor = 12;

        public string HashPassword(string plainTextPassword)
        {
            // BCrypt automatically generates and embeds a random salt in the hash.
            // The output string contains: algorithm version + cost factor + salt + hash
            // e.g. $2a$12$N9qo8uLOickgx2ZMRZoMye...
            return BCrypt.Net.BCrypt.HashPassword(plainTextPassword, WorkFactor);
        }

        public bool VerifyPassword(string plainTextPassword, string hashedPassword)
        {
            // BCrypt extracts the salt from the stored hash automatically,
            // so you don't need to store salt separately.
            return BCrypt.Net.BCrypt.Verify(plainTextPassword, hashedPassword);
        }
    }
}
