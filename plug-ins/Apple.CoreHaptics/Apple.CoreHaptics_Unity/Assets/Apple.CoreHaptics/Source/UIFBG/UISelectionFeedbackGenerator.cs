using System;

namespace Apple.UIFBG
{
	public class UISelectionFeedbackGenerator : IFeedbackGenerator
	{
		private IntPtr _generatorPtr;
		
		public UISelectionFeedbackGenerator()
		{
			// Every other member already no-ops on a zero pointer; without this guard the constructor would be the
			// one place that enters native code on a platform that has no Core Haptics library.
			if (!Apple.CoreHaptics.CHInteropUtility.NativeLibraryAvailable)
			{
				return;
			}

			_generatorPtr = UIFeedbackGeneratorInterface.CreateSelectionGenerator();
		}

		public void Prepare()
		{
			if (_generatorPtr != IntPtr.Zero)
			{
				UIFeedbackGeneratorInterface.PrepareGenerator(_generatorPtr);
			}
		}

		public void Trigger()
		{
			if (_generatorPtr != IntPtr.Zero)
			{
				UIFeedbackGeneratorInterface.TriggerSelectionGenerator(_generatorPtr);
			}
		}

		public void Destroy()
		{
			if (_generatorPtr != IntPtr.Zero)
			{
				UIFeedbackGeneratorInterface.DestroySelectionGenerator(_generatorPtr);
				_generatorPtr = IntPtr.Zero;
			}
		}
	}
}
