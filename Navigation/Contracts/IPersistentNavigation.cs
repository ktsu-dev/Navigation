// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.Navigation.Contracts;

using System.Threading;
using System.Threading.Tasks;

/// <summary>
/// A navigation stack whose state can be saved to and loaded from a persistence provider
/// </summary>
/// <typeparam name="T">The type of navigation items in the stack</typeparam>
/// <remarks>
/// Nothing is saved automatically: call <see cref="SaveStateAsync"/> whenever the state should survive a restart.
/// </remarks>
public interface IPersistentNavigation<T> : INavigation<T> where T : class, INavigationItem
{
	/// <summary>
	/// Saves the current navigation state using the persistence provider
	/// </summary>
	/// <param name="cancellationToken">A cancellation token</param>
	/// <returns>A task representing the asynchronous save operation</returns>
	public Task SaveStateAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// Loads navigation state using the persistence provider
	/// </summary>
	/// <param name="cancellationToken">A cancellation token</param>
	/// <returns>
	/// A task whose result is true if a state was loaded, or false if there was none or it was invalid, in which
	/// case the stack is left unchanged
	/// </returns>
	public Task<bool> LoadStateAsync(CancellationToken cancellationToken = default);
}
