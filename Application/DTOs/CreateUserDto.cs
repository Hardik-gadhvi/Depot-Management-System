namespace Application.DTOs
{
    /// <summary>
    /// A new account, together with the first role it is granted.
    ///
    /// The assignment is not optional. Sign-in requires at least one active role
    /// mapping, so creating an account without one produced a user who could
    /// never log in and could only be repaired with hand-written SQL. Making the
    /// grant part of the same request removes that state entirely.
    /// </summary>
    public class CreateUserDto
    {
        public string UserName { get; set; } = null!;
        public string Email { get; set; } = null!;
        public string Password { get; set; } = null!;

        public AssignRoleDto Assignment { get; set; } = null!;
    }
}
