using CrashEngine.Core;
using PS2BehaviourCommand = Twinsanity.TwinsanityInterchange.Implementations.PS2.Items.RM2.Code.AgentLab.PS2BehaviourCommand;

namespace CrashLauncher;

// Amedo 2026-12-02
public sealed partial class GameScene
{
	private readonly record struct AnimSelection(Entity? Target, int Joint, (PS2BehaviourCommand Cmd, int Slot)? Event);

	private AnimSelection _animSelSnapshot;
	private int _animUndoVersionAtSync = -1;

	private sealed class AnimSelectionAction : IEditAction
	{
		public required GameScene Scene;
		public required AnimSelection Before, After;
		public void Undo() => Scene.ApplyAnimSelection(Before);
		public void Redo() => Scene.ApplyAnimSelection(After);
		public IEnumerable<Entity> AffectedEntities => Array.Empty<Entity>();
	}

	private AnimSelection CurrentAnimSelection => new(_animTarget, _animJoint, _selEvent);

	private void SyncAnimSelSnapshot()
	{
		_animSelSnapshot = CurrentAnimSelection;
		_animUndoVersionAtSync = _animUndo.Version;
	}

	private void RecordAnimSelectionChangeIfAny()
	{
		var now = CurrentAnimSelection;
		if (_animUndoVersionAtSync != _animUndo.Version) { SyncAnimSelSnapshot(); return; }
		if (now == _animSelSnapshot) return;
		_animUndo.Push(new AnimSelectionAction { Scene = this, Before = _animSelSnapshot, After = now });
		SyncAnimSelSnapshot();
	}

	private void ApplyAnimSelection(AnimSelection s)
	{
		if (s.Target != _animTarget && s.Target is { } target)
		{
			var root = target;
			while (root.Parent is not null) root = root.Parent;
			if (Roots.Contains(root)) SetAnimTarget(target);
		}
		if (s.Target == _animTarget)
		{
			_animJoint = s.Joint;
			_selEvent = s.Event;
		}
		SyncAnimSelSnapshot();
	}
}
