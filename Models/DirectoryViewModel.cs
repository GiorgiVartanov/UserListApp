namespace UserListApp.Models;

public record DirectoryViewModel(Member Current, IReadOnlyList<Member> Members);
