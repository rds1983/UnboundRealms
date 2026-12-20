using Myra.Graphics2D.UI;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Ui
{
	/// <summary>
	/// Application main menu: a header label and a vertical menu with actions to create a world,
	/// load an existing world, or quit.
	/// </summary>
	public partial class MainMenu
	{
		private readonly WorldStorage _storage = new();

		public MainMenu()
		{
			BuildUI();
			HorizontalAlignment = HorizontalAlignment.Center;
			VerticalAlignment = VerticalAlignment.Center;

			_itemCreateWorld.Selected += (_, _) => UR.Game.ShowNewWorldScreen();
			_itemLoadWorld.Selected += (_, _) => UR.Game.ShowLoadWorldScreen();
			_itemQuit.Selected += (_, _) => UR.Game.Exit();
		}

		/// <summary>Refreshes the load item enabled state from saved worlds on disk.</summary>
		public void Refresh()
		{
			try
			{
				_itemLoadWorld.Enabled = _storage.ListWorlds().Count > 0;
			}
			catch (Exception ex)
			{
				_itemLoadWorld.Enabled = false;
				UiDialogs.ShowError(this, "World Storage Error", ex);
			}
		}
	}
}
