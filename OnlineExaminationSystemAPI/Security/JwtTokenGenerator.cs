//using Microsoft.IdentityModel.Tokens;
//using OnlineExaminationSystem.Server.Model.Entities;
//using OnlineExaminationSystem.Server.Security;
//using System.Security.Claims;
//using System.Text;

//namespace OnlineExaminationSystem.Server.Security
//{
//    public class JwtTokenGenerator
//    {
//    }
//}
//using System.IdentityModel.Tokens.Jwt;
//using System.Security.Claims;
//using System.Text;
//using Microsoft.Extensions.Configuration;
//using Microsoft.IdentityModel.Tokens;
//using OnlineExaminationSystem.Application.Interfaces;
//using OnlineExaminationSystem.Domain.Entities;

using OnlineExaminationSystem.Server.Interfaces;

namespace OnlineExaminationSystem.Server.Security;

public class JwtTokenGenerator : IJwtTokenGenerator
{
    private readonly IConfiguration _configuration;

    public JwtTokenGenerator(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    //public string GenerateAccessToken(User user)
    //{
    //    var jwtSettings = _configuration.GetSection("Jwt");
    //    var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["Key"]!));
    //    var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

    //    var claims = new List<Claim>
    //    {
    //        new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
    //        new(ClaimTypes.Email, user.Email),
    //        new(ClaimTypes.Role, user.Role.ToString()),
    //    };

    //    if (user.CollegeId.HasValue)
    //    {
    //        claims.Add(new Claim("CollegeId", user.CollegeId.Value.ToString()));
    //    }

    //    var token = new JwtSecurityToken(
    //        issuer: jwtSettings["Issuer"],
    //        audience: jwtSettings["Audience"],
    //        claims: claims,
    //        expires: DateTime.UtcNow.AddMinutes(15), // short-lived access token, per our Phase 1 plan
    //        signingCredentials: credentials
    //    );

    //    return new JwtSecurityTokenHandler().WriteToken(token);
    //}
}