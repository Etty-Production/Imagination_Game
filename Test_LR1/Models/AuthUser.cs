using Microsoft.AspNetCore.Identity;

namespace Test_LR1.Models
{
    public class AuthUser : IdentityUser
    {
        public string UserNickName { get; set; } = string.Empty;
    }
}
