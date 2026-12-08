using System.ComponentModel.DataAnnotations;

namespace Test_LR1.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "Введите Имя")]
    [Display(Name = "Имя")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Введите пароль")]
    [DataType(DataType.Password)]
    [Display(Name = "Пароль")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Запомнить меня")]
    public bool RememberMe { get; set; }
}