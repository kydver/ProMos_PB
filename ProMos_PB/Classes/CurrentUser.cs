// CurrentUser.cs
namespace ProMos_PB.Windows    // или просто ProMos_PB, если хочешь глобально
{
    public static class CurrentUser
    {
        public static int Id { get; set; }
        public static string Login { get; set; }
        public static string Role { get; set; }
        public static string FullName { get; set; }
        public static string Specialization { get; set; }
        public static string Grade { get; set; }

        public static void Clear()
        {
            Id = 0;
            Login = Role = FullName = Specialization = Grade = "";
        }
    }
}