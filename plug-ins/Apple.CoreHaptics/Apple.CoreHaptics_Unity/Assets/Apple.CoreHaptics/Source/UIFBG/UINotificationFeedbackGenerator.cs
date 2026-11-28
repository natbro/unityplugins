using System;
// ReSharper disable UnusedMember.Global

namespace Apple.UIFBG
{
	public class UINotificationFeedbackGenerator : IFeedbackGenerator
	{
		private IntPtr _generatorPtr;
		
		public UINotificationFeedbackGenerator()
		{
			// Every other member already no-ops on a zero pointer; without this guard the constructor would be the
			// one place that enters native code on a platform that has no Core Haptics library.
			if (!Apple.CoreHaptics.CHInteropUtility.NativeLibraryAvailable)
			{
				return;
			}

			_generatorPtr = UIFeedbackGeneratorInterface.CreateNotificationGenerator();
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
			Trigger(UINotificationStyle.Success);
		}

		public void Trigger(UINotificationStyle notificationStyle)
		{
			if (_generatorPtr != IntPtr.Zero)
			{
				UIFeedbackGeneratorInterface.TriggerNotificationGenerator(_generatorPtr, (int)notificationStyle);
			}
		}

		public void Destroy()
		{
			if (_generatorPtr != IntPtr.Zero)
			{
				UIFeedbackGeneratorInterface.DestroyNotificationGenerator(_generatorPtr);
				_generatorPtr = IntPtr.Zero;
			}
		}
		
		public enum UINotificationStyle
		{
			Error = 0,
			Success = 1,
			Warning = 2
		}
	}
}
