using System;
using System.Collections;
using MelonLoader;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.XR;

namespace PowerWashVR.Game;

internal sealed class Mirror
{
	private readonly MelonLogger.Instance log;

	private CommandBuffer? buffer;

	private object? routine;

	private bool failed;

	private bool loggedRoute;

	internal XRDisplaySubsystem? Display;

	private bool loggedRoutine;

	private string lastRoute = "";

	private int lastFrame = -1;

	private int refusals;

	internal Func<RenderTexture?>? Override;

	internal Mirror(MelonLogger.Instance log)
	{
		this.log = log;
	}

	internal void Start()
	{
		if (buffer == null)
		{
			buffer = new CommandBuffer
			{
				name = "PowerWashVR Mirror"
			};
		}
		try
		{
			Display?.SetPreferredMirrorBlitMode(-2);
			XRSystem.SetMirrorViewMode(-2);
		}
		catch (Exception ex)
		{
			log.Msg("mirror: preferred mode not set (" + ex.GetType().Name + ")");
		}
		if (routine == null)
		{
			routine = MelonCoroutines.Start(EndOfFrame());
		}
	}

	private IEnumerator EndOfFrame()
	{
		WaitForEndOfFrame wait = new WaitForEndOfFrame();
		while (!failed)
		{
			yield return wait;
			if (!loggedRoutine)
			{
				loggedRoutine = true;
				log.Msg("mirror: end-of-frame hook running");
			}
			Blit();
		}
	}

	internal void AfterEyeCamera()
	{
		if (!loggedRoutine)
		{
			Blit();
		}
	}

	private void Blit()
	{
		XRDisplaySubsystem display = Display;
		if (display == null || !display.running || buffer == null || Time.frameCount == lastFrame)
		{
			return;
		}
		try
		{
			buffer.Clear();
			string route = "";
			int mode = -2;
			RenderTexture smooth = Override?.Invoke();
			XRDisplaySubsystem.XRMirrorViewBlitDesc desc;
			if ((object)smooth != null && smooth != null)
			{
				buffer.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
				buffer.Blit(new RenderTargetIdentifier(smooth), new RenderTargetIdentifier(BuiltinRenderTextureType.CameraTarget));
				route = "smooth camera";
			}
			else if (display.GetMirrorViewBlitDesc(null, out desc, mode) && desc.nativeBlitAvailable)
			{
				display.AddGraphicsThreadMirrorViewBlit(buffer, desc.nativeBlitInvalidStates, mode);
				route = "native mirror blit";
			}
			else
			{
				int passes = display.GetRenderPassCount();
				RenderTexture eye = null;
				if (passes > 0)
				{
					eye = display.GetRenderTextureForRenderPass(passes - 1);
				}
				if ((object)eye == null || eye == null)
				{
					if (++refusals == 120)
					{
						log.Warning($"mirror: no eye buffer to copy ({passes} render pass(es)); the window will not update");
					}
					return;
				}
				int slice = ((passes == 1 && eye.volumeDepth > 1) ? 1 : 0);
				buffer.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
				float windowAspect = ((Screen.height > 0) ? ((float)Screen.width / (float)Screen.height) : 1.7777778f);
				float eyeAspect = ((eye.height > 0) ? ((float)eye.width / (float)eye.height) : 1f);
				float sx = 1f;
				float sy = 1f;
				if (windowAspect > eyeAspect)
				{
					sy = eyeAspect / windowAspect;
				}
				else
				{
					sx = windowAspect / eyeAspect;
				}
				buffer.Blit(new RenderTargetIdentifier(eye), new RenderTargetIdentifier(BuiltinRenderTextureType.CameraTarget), new Vector2(sx, 0f - sy), new Vector2((1f - sx) * 0.5f, (1f + sy) * 0.5f), slice, 0);
				route = $"eye buffer copy, pass {passes - 1} of {passes}";
			}
			lastFrame = Time.frameCount;
			Graphics.ExecuteCommandBuffer(buffer);
			Note(route);
			if (route != lastRoute)
			{
				if (lastRoute.Length > 0)
				{
					log.Msg("mirror: window now shows the " + ((route == "smooth camera") ? "smooth camera" : "right eye"));
				}
				lastRoute = route;
			}
		}
		catch (Exception ex)
		{
			failed = true;
			log.Warning($"mirror: {ex.GetType().Name}: {ex.Message} - the window will not update");
		}
	}

	private void Note(string route)
	{
		if (!loggedRoute)
		{
			loggedRoute = true;
			log.Msg("mirror: right eye to the window (" + route + ")");
		}
	}
}
