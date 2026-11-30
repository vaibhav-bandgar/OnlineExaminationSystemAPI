//using MediatR;

//namespace OnlineExaminationSystem.Server.Model.Auth.Login
//{
//    public class LoginCommand
//    {
//    }
//}
//using MediatR;
using OnlineExaminationSystem.Server.Model.Auth.Dtos;

namespace OnlineExaminationSystem.Server.Model.Auth.Login;

public record LoginCommand(string Email, string Password); //: IRequest<Result<AuthResponseDto>>;