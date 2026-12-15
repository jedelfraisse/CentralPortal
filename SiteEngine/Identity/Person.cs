namespace SiteEngine.Identity;

// Someone a group keeps a record of (CLAUDE.md §0c, md/YoungMembers.md): a
// PTA member, a pool league player, a union steward, a student with no email.
// A Person may have no Account (login). An Account is linked to at most one
// Person: the one who signs in with it.
//
// One Person per email: a group adding someone by email reuses the Person
// who already has it (with or without an account), and when that email
// first signs in, its new account is connected to that Person rather than
// starting a second record (PersonService.ForEmailAsync).
public class Person
{
	public Guid Id { get; set; } = Guid.NewGuid();

	// The Account, once this person has signed in. Null: no login yet (or never,
	// e.g. a young member managed by a guardian).
	public string? IdentityUserId { get; set; }
	public ApplicationUser? IdentityUser { get; set; }

	public string FirstName { get; set; } = string.Empty;
	public string LastName { get; set; } = string.Empty;
	public string DisplayName { get; set; } = string.Empty;

	// Lower case, trimmed. For an account holder, their sign-in email unless
	// they changed it; for someone without an account, how the group reached them.
	public string? Email { get; set; }
	public string? Phone { get; set; }

	// Who this record belongs to while it has no account (md/DataRights.md):
	// the group that added it. Permanently deleting that group deletes the
	// record too, unless another group also has a role for them. Once the
	// person signs in, the record is theirs.
	public Guid? AddedByOrganizationId { get; set; }

	public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
	public DateTimeOffset UpdatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}
