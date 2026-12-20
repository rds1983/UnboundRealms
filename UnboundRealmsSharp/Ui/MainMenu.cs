using Myra.Graphics2D.UI;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Ui
{
	/// <summary>
	/// Application main menu with actions to create a world, load an existing world, or quit.
	/// </summary>
	public partial class MainMenu
	{
		private readonly WorldStorage _storage = new();

		public MainMenu()
		{
			BuildUI();
			HorizontalAlignment = HorizontalAlignment.Center;
			VerticalAlignment = VerticalAlignment.Center;

			_buttonCreateWorld.Click += (_, _) => UR.Game.ShowNewWorldScreen();
			_buttonLoadWorld.Click += (_, _) => UR.Game.ShowLoadWorldScreen();
			_buttonQuit.Click += (_, _) => UR.Game.Exit();
		}

		/// <summary>Refreshes the load button state from saved worlds on disk.</summary>
		public void Refresh()
		{
			try
			{
				_buttonLoadWorld.Enabled = _storage.ListWorlds().Count > 0;
			}
			catch (Exception ex)
			{
				_buttonLoadWorld.Enabled = false;
				UiDialogs.ShowError(this, "World Storage Error", ex);
			}
		}
	}
}
