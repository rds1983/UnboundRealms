using Microsoft.Xna.Framework;
using Myra.Graphics2D.UI;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Ui
{
	/// <summary>
	/// "Load Existing World" form: lists saved worlds and handles loading and deleting them.
	/// </summary>
	public partial class LoadWorld
	{
		private readonly WorldStorage _storage = new();
		private IReadOnlyList<string> _worlds = Array.Empty<string>();
		private bool _busy;

		public LoadWorld()
		{
			BuildUI();
			HorizontalAlignment = HorizontalAlignment.Center;
			VerticalAlignment = VerticalAlignment.Center;
			_listWorlds.SelectionMode = SelectionMode.Single;
			_listWorlds.SelectedIndexChanged += (_, _) => UpdateButtons();
			_buttonLoad.Click += (_, _) => OnLoadClicked();
			_buttonDelete.Click += (_, _) => OnDeleteClicked();
			_buttonBack.Click += (_, _) => UR.Game.ShowMainMenu();
			UpdateButtons();
		}

		/// <summary>Name of the world selected in the list, or null when nothing is selected.</summary>
		public string? SelectedWorld
		{
			get
			{
				var index = _listWorlds.SelectedIndex;
				if (index is null || index < 0 || index >= _worlds.Count)
					return null;

				return _worlds[index.Value];
			}
		}

		/// <summary>Refreshes the world list from disk. Returns false when no worlds remain.</summary>
		public bool Refresh()
		{
			IReadOnlyList<string> worlds;
			try
			{
				worlds = _storage.ListWorlds();
			}
			catch (Exception ex)
			{
				UiDialogs.ShowError(this, "World Storage Error", ex);
				return false;
			}

			if (worlds.Count == 0)
				return false;

			_busy = false;
			_listWorlds.Enabled = true;
			SetStatus(string.Empty);
			SetWorlds(worlds);
			return true;
		}

		/// <summary>Populates the list and selects the first saved world when available.</summary>
		public void SetWorlds(IReadOnlyList<string> worlds)
		{
			_worlds = worlds ?? throw new ArgumentNullException(nameof(worlds));
			_listWorlds.Widgets.Clear();
			for (var i = 0; i < worlds.Count; i++)
			{
				_listWorlds.Widgets.Add(new Label
				{
					Text = worlds[i],
					TextColor = new Color(220, 226, 236)
				});
			}

			_listWorlds.SelectedIndex = worlds.Count > 0 ? 0 : null;
			UpdateButtons();
		}

		/// <summary>Updates the loading/status label shown below the world list (main thread).</summary>
		public void SetStatus(string? message)
		{
			message ??= string.Empty;
			if (_labelProgress.Text == message)
				return;

			_labelProgress.Text = message;
		}

		private void OnLoadClicked()
		{
			if (_busy)
				return;

			var worldName = SelectedWorld;
			if (worldName is null)
				return;

			SetBusy(true);
			SetStatus("Loading world...");
			_ = Task.Run(() =>
			{
				try
				{
					var world = _storage.Load(
						worldName,
						stage => UR.Game.QueueUIAction(() => SetStatus(stage)));
					UR.Game.QueueUIAction(() => OnLoadCompleted(world, null));
				}
				catch (Exception ex)
				{
					UR.Game.QueueUIAction(() => OnLoadCompleted(null, ex));
				}
			});
		}

		private void OnLoadCompleted(WorldMap? world, Exception? error)
		{
			if (error is not null)
			{
				SetBusy(false);
				SetStatus(string.Empty);
				UiDialogs.ShowError(this, "Load World Failed", error);
				if (!Refresh())
					UR.Game.ShowMainMenu();
				return;
			}

			_busy = false;
			UR.Game.LaunchWorld(world!);
		}

		private void OnDeleteClicked()
		{
			if (_busy)
				return;

			var worldName = SelectedWorld;
			if (worldName is null)
				return;

			var desktop = Desktop;
			if (desktop is null)
				return;

			var dialog = Dialog.CreateMessageBox("Delete World", $"Delete saved world \"{worldName}\"? This cannot be undone.");
			if (dialog.ButtonOk.Content is Label okLabel)
				okLabel.Text = "Delete";
			dialog.Closed += (_, _) =>
			{
				if (dialog.Result)
					DeleteWorld(worldName);
			};
			dialog.ShowModal(desktop);
		}

		private void DeleteWorld(string worldName)
		{
			try
			{
				_storage.Delete(worldName);
			}
			catch (Exception ex)
			{
				UiDialogs.ShowError(this, "Delete World Failed", ex);
			}

			if (!Refresh())
				UR.Game.ShowMainMenu();
		}

		private void SetBusy(bool busy)
		{
			_busy = busy;
			_listWorlds.Enabled = !busy;
			UpdateButtons();
		}

		private void UpdateButtons()
		{
			var hasSelection = !_busy && SelectedWorld is not null;
			_buttonLoad.Enabled = hasSelection;
			_buttonDelete.Enabled = hasSelection;
			_buttonBack.Enabled = !_busy;
		}
	}
}
