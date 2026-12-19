namespace Grekov.Abstractions.Packaging.Diagnostics;

[Flags]
public enum PackageIssueFlags
{
	None = 0,
	Static = 1,
	BlocksLoading = 2
}
