using System.Globalization;
using Myra.Graphics2D.UI;
using UnboundRealmsSharp.World;

namespace UnboundRealmsSharp.Ui
{
	/// <summary>
	/// "Create New World" form: validation, background world generation, saving, and progress
	/// display all live here.
	/// </summary>
	public partial class NewWorld
	{
		/// <summary>World sizes mapped from the size combo (2x2, 4x4, 8x8 km).</summary>
		public static readonly int[] WorldSizeValues = [32, 64, 128];

		private readonly WorldStorage _storage = new();
		private bool _busy;

		public NewWorld()
		{
			BuildUI();
			HorizontalAlignment = HorizontalAlignment.Center;
			VerticalAlignment = VerticalAlignment.Center;

			_buttonCreate.Click += (_, _) => OnCreateClicked();
			_buttonBack.Click += (_, _) => UR.Game.ShowMainMenu();
			_buttonRandomSeed.Click += (_, _) => RandomizeSeed();
			ResetForm();
		}

		/// <summary>Trimmed world name entered by the user, or an empty string.</summary>
		public string WorldName => _textName.Text?.Trim() ?? string.Empty;

		/// <summary>Selected index in the world size combo (0 = small, 1 = normal, 2 = large).</summary>
		public int SelectedSizeIndex => _comboSize.SelectedIndex ?? 1;

		/// <summary>Resets all fields to their defaults for a fresh new-world request.</summary>
		public void ResetForm()
		{
			_textName.Text = string.Empty;
			RandomizeSeed();
			_comboSize.SelectedIndex = 1;
			_textElevation.Text = "120";
			_textWaterLevel.Text = "0.35";
			SetValidationError(string.Empty);
			SetProgress(string.Empty);
			SetBusy(false);
		}

		private void OnCreateClicked()
		{
			if (_busy)
				return;

			SetValidationError(string.Empty);
			if (!TryBuildRequest(out var worldName, out var parameters, out var error))
			{
				SetValidationError(error);
				return;
			}

			StartGeneration(worldName, parameters);
		}

		/// <summary>Runs generation and saving on a worker thread, marshaling UI updates back to Update.</summary>
		private void StartGeneration(string worldName, WorldParameters parameters)
		{
			SetBusy(true);
			SetProgress("Starting...");
			_ = Task.Run(() =>
			{
				try
				{
					var world = new WorldGenerator().Generate(parameters, ReportProgress);
					UR.Game.QueueUIAction(() => SetProgress("Saving world..."));
					_storage.Save(worldName, world);
					UR.Game.QueueUIAction(() => OnGenerationCompleted(world, null));
				}
				catch (Exception ex)
				{
					UR.Game.QueueUIAction(() => OnGenerationCompleted(null, ex));
				}
			});
		}

		/// <summary>Queues one progress update per generation stage to be rendered on the main thread.</summary>
		private void ReportProgress(WorldGenerationProgress progress)
		{
			var percent = (int)MathF.Round(progress.Fraction * 100f);
			var text = $"{progress.Stage} ({progress.Step}/{progress.TotalSteps}, {percent}%)";
			UR.Game.QueueUIAction(() => SetProgress(text));
		}

		private void OnGenerationCompleted(WorldMap? world, Exception? error)
		{
			if (error is not null)
			{
				SetBusy(false);
				SetProgress(string.Empty);
				UiDialogs.ShowError(this, "World Generation Failed", error);
				return;
			}

			_busy = false;
			UR.Game.LaunchWorld(world!);
		}

		private bool TryBuildRequest(out string worldName, out WorldParameters parameters, out string error)
		{
			worldName = string.Empty;
			parameters = null!;
			error = string.Empty;

			try
			{
				worldName = _storage.ValidateNewWorldName(WorldName);
			}
			catch (ArgumentException ex)
			{
				error = ex.Message;
				return false;
			}

			if (!TryGetSeed(out var seed))
			{
				error = "Seed must be a valid integer.";
				return false;
			}

			if (!TryGetElevation(out var elevation))
			{
				error = "Elevation must be a valid number.";
				return false;
			}

			if (!float.IsFinite(elevation) || elevation <= 0f)
			{
				error = "Elevation must be a positive number.";
				return false;
			}

			if (!TryGetWaterLevel(out var waterLevel))
			{
				error = "Water level must be a valid number.";
				return false;
			}

			if (!float.IsFinite(waterLevel) || waterLevel < 0f || waterLevel > 1f)
			{
				error = "Water level must be between 0 and 1.";
				return false;
			}

			var sizeIndex = SelectedSizeIndex;
			if (sizeIndex < 0 || sizeIndex >= WorldSizeValues.Length)
			{
				error = "Select a valid world size.";
				return false;
			}

			parameters = new WorldParameters
			{
				Seed = seed,
				Size = WorldSizeValues[sizeIndex],
				Elevation = elevation,
				WaterLevel = waterLevel
			};

			try
			{
				parameters.Validate();
			}
			catch (ArgumentException ex)
			{
				error = ex.Message;
				return false;
			}

			return true;
		}

		private bool TryGetSeed(out int seed) =>
			int.TryParse(_textSeed.Text?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out seed);

		private bool TryGetElevation(out float elevation) =>
			float.TryParse(_textElevation.Text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out elevation);

		private bool TryGetWaterLevel(out float waterLevel) =>
			float.TryParse(_textWaterLevel.Text?.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out waterLevel);

		private void SetValidationError(string? message)
		{
			_labelValidation.Text = message ?? string.Empty;
		}

		private void SetProgress(string? message)
		{
			message ??= string.Empty;
			if (_labelProgress.Text != message)
				_labelProgress.Text = message;
		}

		private void SetBusy(bool busy)
		{
			_busy = busy;
			_textName.Enabled = !busy;
			_textName.Readonly = busy;
			_textSeed.Enabled = !busy;
			_textSeed.Readonly = busy;
			_textElevation.Enabled = !busy;
			_textElevation.Readonly = busy;
			_textWaterLevel.Enabled = !busy;
			_textWaterLevel.Readonly = busy;
			_comboSize.Enabled = !busy;
			_buttonRandomSeed.Enabled = !busy;
			_buttonCreate.Enabled = !busy;
			_buttonBack.Enabled = !busy;
		}

		private void RandomizeSeed()
		{
			_textSeed.Text = Random.Shared.Next(1, int.MaxValue).ToString(CultureInfo.InvariantCulture);
		}
	}
}
