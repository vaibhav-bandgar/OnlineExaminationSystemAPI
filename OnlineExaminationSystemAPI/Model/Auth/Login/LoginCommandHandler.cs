//namespace OnlineExaminationSystem.Server.Model.Auth.Login
//{
//    public class LoginCommandHandler
//    {
//    }
//}
//using MediatR;
using OnlineExaminationSystem.Server.Interfaces;
using OnlineExaminationSystem.Server.Model.Auth;
using OnlineExaminationSystem.Server.Model.Auth.Dtos;
using OnlineExaminationSystem.Server.Model.Auth.Login;
using OnlineExaminationSystem.Server.Model.Entities;
using OnlineExaminationSystem.Server.Model.Enums;
using OnlineExaminationSystemAPI.Model.Auth.user;
using System.Security.Cryptography.X509Certificates;

namespace OnlineExaminationSystem.Application.Auth.Commands.Login;

public class LoginCommandHandler //: IRequestHandler<LoginCommand, Result<AuthResponseDto>>
{
    private readonly IUserRepository _userRepository;
    private readonly IPasswordHasher _passwordHasher;
    private readonly IJwtTokenGenerator _jwtTokenGenerator;

    public LoginCommandHandler(
        IUserRepository userRepository,
        IPasswordHasher passwordHasher,
        IJwtTokenGenerator jwtTokenGenerator)
    {
        _userRepository = userRepository;
        _passwordHasher = passwordHasher;
        _jwtTokenGenerator = jwtTokenGenerator;
    }

    public async Task<Result<AuthResponseDto>> Handle(
        LoginCommand request,
        CancellationToken cancellationToken)
    {
        //var user = await _userRepository.GetByEmailAsync(request.Email);
        var user = new User();

        //if (user is null || user.PasswordHash is null ||
        //    !_passwordHasher.Verify(request.Password, user.PasswordHash))
        //{
        //    return Result<AuthResponseDto>.Fail("Invalid email or password.");
        //}

        //if (user.Status != UserStatus.Active)
        //{
        //    return Result<AuthResponseDto>.Fail(
        //        $"Your account is currently {user.Status}. Please wait for approval or contact your admin.");
        //}

        //var token = _jwtTokenGenerator.GenerateAccessToken(user);
        var token = "";

        return Result<AuthResponseDto>.Ok(new AuthResponseDto
        {
            UserId = user.UserId,
            FirstName = user.FirstName,
            Email = user.Email,
            Role = user.Role.ToString(),
            Status = user.Status.ToString(),
            AccessToken = token
        });
    }
}