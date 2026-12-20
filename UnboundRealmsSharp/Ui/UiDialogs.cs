using Myra.Graphics2D.UI;

namespace UnboundRealmsSharp.Ui;

/// <summary>Shared Myra modal dialog helpers for UI forms.</summary>
internal static class UiDialogs
{
	/// <summary>Shows an error message box over the form's desktop.</summary>
	public static void ShowError(Widget owner, string title, Exception exception)
	{
		var desktop = owner.Desktop;
		if (desktop is null)
			return;

		var message = $"{exception.GetType().Name}: {exception.Message}";
		var dialog = Dialog.CreateMessageBox(title, message);
		dialog.ButtonCancel.Visible = false;
		if (dialog.ButtonOk.Content is Label okLabel)
			okLabel.Text = "OK";
		dialog.ShowModal(desktop);
	}
}
