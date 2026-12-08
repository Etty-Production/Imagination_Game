using System.ComponentModel.DataAnnotations;

namespace Test_LR1.Models
{
    public class Player
    {
        [Key]
        public string UserId { get; private set; } = string.Empty;

        [Required]
        public int Location_X { get; set; }

        [Required]
        public int Location_Y { get; set; }

        [Required]
        public bool IsActive { get; set; }

        [Required]
        public int HP { get; set; }

        // Конструктор для EF Core.
        private Player()
        {
        }

        public Player(string userId, int HP)
        {
            UserId = userId;
            this.HP = HP;
            IsActive = true;
        }

        public void UpdatePosition(int x, int y)
        {
            Location_X = x;
            Location_Y = y;
        }

        public static bool TestUserId(string userId)
        {
            return !string.IsNullOrWhiteSpace(userId);
        }

        public Player Clone()
        {
            return (Player)MemberwiseClone();
        }
    }
}
