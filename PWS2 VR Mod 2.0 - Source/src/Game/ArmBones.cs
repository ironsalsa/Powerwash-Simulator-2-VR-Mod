using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using MelonLoader;
using MelonLoader.Utils;
using UnityEngine;

namespace PowerWashVR.Game;

internal static class ArmBones
{
	private static readonly string File = Path.Combine(MelonEnvironment.UserDataDirectory, "PowerWashVR", "ArmBones.txt");

	private static Dictionary<string, (string Root, string[] Bones)>? known;

	private static readonly System.Collections.Generic.HashSet<string> reported = new System.Collections.Generic.HashSet<string>();

	private static readonly string SkeletonFile = Path.Combine(MelonEnvironment.UserDataDirectory, "PowerWashVR", "ArmSkeleton.txt");

	private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

	internal static IntPtr RebuiltFor;

	internal static bool HoldKnown;

	internal static Vector3 HoldPosition;

	internal static Quaternion HoldRotation = Quaternion.identity;

	private static List<(string Path, Vector3 P, Quaternion R, Vector3 S)>? nodes;

	private static readonly string[]? BuiltInSkeleton = new string[62]
	{
		"hold: 0.0061254688,-0.018683964,-0.11354947|-0.6682851,-0.7275052,0.066936076,0.1401852", "node: Rig_PlayerArms|-0.0948,0.0922,-0.321|-0,-0,-0,1|1,1,1", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual|0,0,0|0,0,0,1|1,1,1", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse|0,-1.72,-0.1|0,0,0,1|1,1,1", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE|0,0,0|-0,-0,-0,1|1,1,1", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig|0,0,0|0,0,0,1|1,1,1", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest|1.1642264E-09,1.2282591,-0.004669236|0.6616994,-0.0014850607,9.625952E-05,0.7497678|1.0000002,0.9999995,0.99999917", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/Neck|1.3344106E-08,8.7493845E-08,-0.2847035|0.26822218,0.017360765,-0.049355906,0.9619353|0.99999994,1,1.0000001", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/Neck/Head|-8.229028E-09,1.3827707E-07,-0.096110485|-0.2164103,-0.007765723,0.07707349,0.9732245|1.0000006,0.9999997,0.9999995", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/Neck/Head/Camera|0.0059543634,0.10277793,-0.11974627|0.008468076,-0.0002450909,-0.02892972,0.9995456|1,1,1",
		"node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder|-0.037149776,-0.16313282,-0.43163276|-0.54205763,-0.5562857,0.38233745,0.5005376|0.99999994,1.0000002,1", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm|7.543713E-08,2.2618042E-07,-0.11213105|-0.319057,-0.5128308,0.141981,0.78425044|1.0000002,1.0000002,1.0024467", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_ArmTwist|5.2154064E-08,-1.4901161E-07,5.2154064E-08|3.6028655E-07,-7.1393976E-07,0.08021178,0.9967779|0.99999976,0.99999976,1.0000008", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm|2.7380884E-07,-9.65083E-08,-0.30649996|-0.071659476,-0.30630833,-0.0016994895,0.9492299|0.99878824,0.999961,1.0020859", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_ForearmTwist|1.3038516E-08,-7.0780516E-08,-0.1324104|4.6436988E-09,-6.542663E-08,0.30495435,0.952367|1,1,1", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand|1.0617077E-07,-3.7252903E-09,-0.26482055|0.10902818,0.40411693,0.22161831,0.8807314|0.9996173,0.9991973,0.9979211", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_Thumb01|0.025732566,-0.019143753,-0.01932039|-0.0901437,0.397433,0.77168,-0.4882941|1.0000004,0.99999964,0.99999994", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_Thumb01/R_Thumb02|-1.0430813E-07,3.1368108E-07,-0.02991668|-0.2950739,0.0024100945,0.0075617013,0.9554415|0.9999999,0.9999998,0.99999994", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_Thumb01/R_Thumb02/R_Thumb03|1.2293458E-07,-6.053597E-08,-0.03214235|-0.10469898,-0.01139194,-0.012610199,0.9943588|0.9999999,1.0000001,1.0000001", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_IndexBase|0.0079767825,0.0067967623,-0.018525224|-0.089171685,-0.1678629,-0.12559316,0.97370267|0.99999976,1,1",
		"node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_IndexBase/R_Index01|-4.246831E-07,-7.450581E-09,-0.07283348|-0.042541776,0.1591922,0.12862389,0.97790796|1,1,0.9999999", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_IndexBase/R_Index01/R_Index02|1.0896474E-07,-2.142042E-08,-0.04573864|-0.5664149,0.036563966,0.010481952,0.82324195|1,0.99999994,0.9999999", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_IndexBase/R_Index01/R_Index02/R_Index03|4.8428774E-07,-7.4505806E-08,-0.028733596|-0.47592428,-0.037953757,-0.0553421,0.87692237|0.99999976,1,1", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_MiddleBase|0.0006129824,0.0059857056,-0.018459562|-0.06422522,-0.049961746,-0.017131042,0.99653673|0.99999976,1,0.9999997", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_MiddleBase/R_Middle01|2.104789E-07,-2.4214387E-08,-0.07438325|-0.21327966,0.025462434,0.0043053664,0.9766499|1.0000001,0.99999994,1.0000002", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_MiddleBase/R_Middle01/R_Middle02|-1.44355E-07,1.1175871E-07,-0.046087008|-0.62192154,-0.00035198973,0.057709377,0.7809501|1,0.99999976,1.0000001", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_MiddleBase/R_Middle01/R_Middle02/R_Middle03|-3.213063E-08,1.3643876E-07,-0.030072726|-0.6684382,0.0627121,-0.011800806,0.7410252|0.9999999,1,1", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_RingBase|-0.0057562036,0.005284056,-0.018403258|-0.05378249,0.06630348,0.07534243,0.99349624|0.99999994,1,1", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_RingBase/R_Ring01|-1.17346644E-07,1.1175871E-08,-0.07279445|-0.2901133,-0.07772393,-0.06527397,0.95159477|0.9999997,0.9999997,0.9999998", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_RingBase/R_Ring01/R_Ring02|3.5366975E-07,5.2154064E-08,-0.041594222|-0.57305795,0.022203801,-0.0076281433,0.8191785|0.99999994,1,0.9999997",
		"node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_RingBase/R_Ring01/R_Ring02/R_Ring03|2.188608E-07,3.7252903E-09,-0.028864304|-0.70304006,-0.025583996,0.016462175,0.7104992|0.9999999,1,1", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_PinkyBase|-0.014055908,0.0043697357,-0.018329415|-0.056985274,0.1491482,0.16263075,0.97368306|0.99999994,1,0.99999994", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_PinkyBase/R_Pinky01|-1.0430813E-07,-1.4901161E-08,-0.070185125|-0.29257867,-0.11111647,-0.14404841,0.9387763|0.9999999,1,1.0000001", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_PinkyBase/R_Pinky01/R_Pinky02|-2.7474016E-08,7.4505806E-08,-0.028842337|-0.35055488,-0.013361665,0.026343223,0.9360763|0.9999999,0.99999994,1.0000004", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_PinkyBase/R_Pinky01/R_Pinky02/R_Pinky03|1.2572855E-07,1.1175871E-08,-0.01998283|-0.6049908,0.0013342199,-0.0075914194,0.7961952|0.9999999,1.0000001,1.0000002", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/R_Shoulder/R_UpperArm/R_LowerArm/R_Hand/R_HandAttachment|0.031699058,-0.036279216,-0.10445754|0.66828465,0.72750485,-0.066936,0.14018512|1,0.9999997,0.9999999", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder|-0.04183914,-0.0035750247,-0.23758529|-0.5418106,0.55845547,-0.3821176,0.49855286|0.9999999,1,0.9999998", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm|-1.4901161E-08,-1.06043444E-07,-0.11213075|-0.33251712,0.024812916,0.06778877,0.9403305|1.0000007,1.0000004,1.0000023", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_ArmTwist|-1.0244548E-08,-9.49949E-08,-5.1455572E-08|-1.5919542E-07,-7.700713E-09,-9.637694E-05,1|0.9999995,0.9999999,0.9999981", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm|-3.5390258E-08,-1.8114224E-07,-0.30649957|8.632992E-08,0.21394564,4.5923375E-08,0.97684556|0.9999996,0.9999998,0.99999887",
		"node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_ForearmTwist|-2.4214387E-08,-4.551839E-08,-0.1324104|-6.3008986E-07,4.0718714E-08,-0.0778141,0.9969679|1,1,0.99999964", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand|-3.3527613E-08,-1.4319085E-07,-0.26482052|-0.06166886,-0.04513904,-0.08118714,0.99376464|1,1,0.9999996", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_Thumb01|-0.025732987,-0.019143641,-0.019320244|0.012955698,0.40602088,0.6057892,0.68410426|1.0000001,0.9999999,0.99999994", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_Thumb01/L_Thumb02|-1.13621354E-07,1.1175871E-07,-0.02991653|-0.25189275,-0.0028293193,-0.007330873,0.96772325|1,1.0000002,1", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_Thumb01/L_Thumb02/L_Thumb03|2.3283064E-08,-5.5879354E-08,-0.032142345|-0.10951653,0.011232645,0.0127672,0.9938395|1,0.99999994,0.9999998", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_IndexBase|-0.007976789,0.006796833,-0.018525252|-0.089171685,0.16786282,0.12559313,0.97370267|0.9999998,1,0.9999999", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_IndexBase/L_Index01|1.8626451E-08,-5.6810677E-08,-0.07283339|-0.015800735,-0.08149355,-0.11079768,0.99037015|1,0.99999976,1", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_IndexBase/L_Index01/L_Index02|4.0978193E-08,-1.3690442E-07,-0.04573875|-0.19074325,-0.043079503,-0.010359586,0.9806395|1,1.0000002,0.9999998", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_IndexBase/L_Index01/L_Index02/L_Index03|7.264316E-08,1.0430813E-07,-0.028733388|-0.1523594,-0.036530018,-0.041673142,0.9867703|1.0000001,1.0000002,1.0000002", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_MiddleBase|-0.00061283633,0.005985569,-0.018459972|-0.05759255,0.04436644,0.014223458,0.99725246|0.9999997,0.99999994,0.99999976",
		"node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_MiddleBase/L_Middle01|-4.4703484E-08,-4.0512532E-07,-0.07438314|-0.053011972,-0.02185598,0.0022144283,0.9983522|1.0000005,1.0000004,1.0000004", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_MiddleBase/L_Middle01/L_Middle02|-7.636845E-08,-8.8941306E-08,-0.04608679|-0.19627261,-0.03513966,-0.055417348,0.9783513|0.99999994,1.0000001,1.0000001", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_MiddleBase/L_Middle01/L_Middle02/L_Middle03|-9.126961E-08,8.614734E-08,-0.030072648|-0.116460875,-0.021924967,-0.002559172,0.99294996|1,1,1", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_RingBase|0.0057563987,0.0052839546,-0.018403277|-0.04089608,-0.07862336,-0.07968229,0.99287295|1.0000002,1,1.0000004", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_RingBase/L_Ring01|4.4703484E-08,-4.33065E-08,-0.07279417|-0.0844027,0.002304317,0.040275585,0.99561477|0.99999934,0.9999997,0.99999964", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_RingBase/L_Ring01/L_Ring02|-2.0489097E-08,8.35862E-08,-0.041594468|-0.196948,-0.017377755,0.01599355,0.9801295|1.0000001,1.0000001,1.0000001", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_RingBase/L_Ring01/L_Ring02/L_Ring03|1.36788E-08,1.7764978E-07,-0.028864102|-0.16491957,0.0055168946,0.073594384,0.9835421|0.99999994,1,0.9999999", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_PinkyBase|0.0140557885,0.004369749,-0.018329507|-0.03858348,-0.16924192,-0.16724862,0.97051346|1,1,0.9999998", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_PinkyBase/L_Pinky01|-2.7008355E-08,-8.381903E-09,-0.07018535|-0.117184244,-1.008033E-05,0.18493876,0.97573847|1.0000001,1.0000001,1.0000001", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_PinkyBase/L_Pinky01/L_Pinky02|-6.053597E-08,-7.727067E-08,-0.028842384|-0.18723081,0.010876546,-0.02419109,0.98195785|0.99999994,1.0000001,1.0000001",
		"node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_PinkyBase/L_Pinky01/L_Pinky02/L_Pinky03|-7.916242E-08,-5.151378E-08,-0.019982494|-0.14050846,0.004801662,-0.0041700825,0.9900591|1.0000002,1,1.0000001", "node: Rig_PlayerArms/CHAR_FPS_DRE_Visual/CameraBoneInverse/CHAR_FPS_DRE/Rig/Chest/L_Shoulder/L_UpperArm/L_LowerArm/L_Hand/L_HandAttachment|0.013387669,-0.032463066,-0.05866973|0.41600245,-0.67786986,-0.3018017,0.5256902|1.0000002,1,1"
	};

	private const string Order = "Chest,Neck,Head,Camera,R_Shoulder,R_UpperArm,R_ArmTwist,R_LowerArm,R_ForearmTwist,R_Hand,R_Thumb01,R_Thumb02,R_Thumb03,R_IndexBase,R_Index01,R_Index02,R_Index03,R_MiddleBase,R_Middle01,R_Middle02,R_Middle03,R_RingBase,R_Ring01,R_Ring02,R_Ring03,R_PinkyBase,R_Pinky01,R_Pinky02,R_Pinky03,R_HandAttachment,L_Shoulder,L_UpperArm,L_ArmTwist,L_LowerArm,L_ForearmTwist,L_Hand,L_Thumb01,L_Thumb02,L_Thumb03,L_IndexBase,L_Index01,L_Index02,L_Index03,L_MiddleBase,L_Middle01,L_Middle02,L_Middle03,L_RingBase,L_Ring01,L_Ring02,L_Ring03,L_PinkyBase,L_Pinky01,L_Pinky02,L_Pinky03,L_HandAttachment";

	private static readonly Dictionary<string, (string Root, string[] Bones)> BuiltIn = new Dictionary<string, (string, string[])>(StringComparer.Ordinal)
	{
		["fps_arms"] = ("Chest", "Chest,Neck,Head,Camera,R_Shoulder,R_UpperArm,R_ArmTwist,R_LowerArm,R_ForearmTwist,R_Hand,R_Thumb01,R_Thumb02,R_Thumb03,R_IndexBase,R_Index01,R_Index02,R_Index03,R_MiddleBase,R_Middle01,R_Middle02,R_Middle03,R_RingBase,R_Ring01,R_Ring02,R_Ring03,R_PinkyBase,R_Pinky01,R_Pinky02,R_Pinky03,R_HandAttachment,L_Shoulder,L_UpperArm,L_ArmTwist,L_LowerArm,L_ForearmTwist,L_Hand,L_Thumb01,L_Thumb02,L_Thumb03,L_IndexBase,L_Index01,L_Index02,L_Index03,L_MiddleBase,L_Middle01,L_Middle02,L_Middle03,L_RingBase,L_Ring01,L_Ring02,L_Ring03,L_PinkyBase,L_Pinky01,L_Pinky02,L_Pinky03,L_HandAttachment".Split(',')),
		["fps_gloves"] = ("Chest", "Chest,Neck,Head,Camera,R_Shoulder,R_UpperArm,R_ArmTwist,R_LowerArm,R_ForearmTwist,R_Hand,R_Thumb01,R_Thumb02,R_Thumb03,R_IndexBase,R_Index01,R_Index02,R_Index03,R_MiddleBase,R_Middle01,R_Middle02,R_Middle03,R_RingBase,R_Ring01,R_Ring02,R_Ring03,R_PinkyBase,R_Pinky01,R_Pinky02,R_Pinky03,R_HandAttachment,L_Shoulder,L_UpperArm,L_ArmTwist,L_LowerArm,L_ForearmTwist,L_Hand,L_Thumb01,L_Thumb02,L_Thumb03,L_IndexBase,L_Index01,L_Index02,L_Index03,L_MiddleBase,L_Middle01,L_Middle02,L_Middle03,L_RingBase,L_Ring01,L_Ring02,L_Ring03,L_PinkyBase,L_Pinky01,L_Pinky02,L_Pinky03,L_HandAttachment".Split(','))
	};

	private static Dictionary<string, (string Root, string[] Bones)> Known()
	{
		if (known != null)
		{
			return known;
		}
		known = new Dictionary<string, (string, string[])>(StringComparer.Ordinal);
		try
		{
			if (System.IO.File.Exists(File))
			{
				string[] array = System.IO.File.ReadAllLines(File);
				foreach (string line in array)
				{
					int colon = line.IndexOf(": ", StringComparison.Ordinal);
					int bar = line.IndexOf(" | ", StringComparison.Ordinal);
					if (colon > 0 && bar > colon)
					{
						Dictionary<string, (string Root, string[] Bones)>? dictionary = known;
						string key = line.Substring(0, colon);
						int num = colon + 2;
						string item = line.Substring(num, bar - num);
						string text = line;
						num = bar + 3;
						dictionary[key] = (item, text.Substring(num, text.Length - num).Split(','));
					}
				}
			}
		}
		catch
		{
		}
		return known;
	}

	internal static void Remember(SkinnedMeshRenderer? skin, MelonLogger.Instance log)
	{
		try
		{
			if ((object)skin == null || skin == null)
			{
				return;
			}
			Mesh mesh = skin.sharedMesh;
			Il2CppReferenceArray<Transform> bones = skin.bones;
			if ((object)mesh == null || mesh == null || bones == null || bones.Length == 0)
			{
				return;
			}
			string[] names = new string[bones.Length];
			for (int index = 0; index < bones.Length; index++)
			{
				names[index] = (((object)bones[index] == null || bones[index] == null) ? "" : bones[index].name);
			}
			string root = (((object)skin.rootBone == null || skin.rootBone == null) ? "" : skin.rootBone.name);
			Dictionary<string, (string, string[])> all = Known();
			if (all.TryGetValue(mesh.name, out var had) && had.Item1 == root && string.Join(",", had.Item2) == string.Join(",", names))
			{
				return;
			}
			all[mesh.name] = (root, names);
			Directory.CreateDirectory(Path.GetDirectoryName(File));
			List<string> lines = new List<string>();
			foreach (KeyValuePair<string, (string, string[])> pair in all)
			{
				lines.Add($"{pair.Key}: {pair.Value.Item1} | {string.Join(",", pair.Value.Item2)}");
			}
			System.IO.File.WriteAllLines(File, lines);
			log.Msg($"hands: bone order of \"{mesh.name}\" learned (root {root}): {string.Join(",", names)}");
		}
		catch (Exception ex)
		{
			log.Msg($"hands: bone order not saved ({ex.GetType().Name}: {ex.Message})");
		}
	}

	internal static void Restore(SkinnedMeshRenderer? skin, Transform pivot, MelonLogger.Instance log)
	{
		try
		{
			if ((object)skin == null || skin == null)
			{
				return;
			}
			Il2CppReferenceArray<Transform> current = skin.bones;
			if (current != null && current.Length > 0)
			{
				return;
			}
			Mesh mesh = skin.sharedMesh;
			if ((object)mesh == null || mesh == null)
			{
				return;
			}
			if (!Known().TryGetValue(mesh.name, out (string, string[]) entry) && !BuiltIn.TryGetValue(mesh.name, out entry))
			{
				if (reported.Add("unknown " + mesh.name))
				{
					log.Msg("hands: \"" + mesh.name + "\" has no bones and its bone order is not known yet (load a level once)");
				}
				return;
			}
			if (entry.Item2.Length != mesh.bindposes.Length)
			{
				if (reported.Add("count " + mesh.name))
				{
					log.Msg($"hands: \"{mesh.name}\" bone order has {entry.Item2.Length} bones, the mesh {mesh.bindposes.Length}; not restored");
				}
				return;
			}
			object name;
			if (entry.Item1.Length > 0)
			{
				(name, _) = entry;
			}
			else
			{
				name = entry.Item2[0];
			}
			if ((object)Hands.FindDeep(pivot, (string)name) == null)
			{
				Rebuild(pivot, log);
			}
			Transform[] bones = new Transform[entry.Item2.Length];
			for (int index = 0; index < bones.Length; index++)
			{
				Transform found = Hands.FindDeep(pivot, entry.Item2[index]);
				if ((object)found == null)
				{
					if (reported.Add("missing " + mesh.name))
					{
						log.Msg($"hands: \"{mesh.name}\" bone {entry.Item2[index]} not under the arms; not restored");
					}
					return;
				}
				bones[index] = found;
			}
			skin.bones = new Il2CppReferenceArray<Transform>(bones);
			Transform root = Hands.FindDeep(pivot, entry.Item1);
			if ((object)root != null)
			{
				skin.rootBone = root;
			}
			log.Msg($"hands: \"{mesh.name}\" had no bones (game 1.4 hub); {bones.Length} put back by name");
		}
		catch (Exception ex)
		{
			if (reported.Add("error"))
			{
				log.Msg($"hands: bones not restored ({ex.GetType().Name}: {ex.Message})");
			}
		}
	}

	private static string F(float v)
	{
		return v.ToString("R", Inv);
	}

	internal static void SaveSkeleton(Transform pivot, SkinnedMeshRenderer? skin, Vector3 holdPosition, Quaternion holdRotation, MelonLogger.Instance log)
	{
		try
		{
			if ((object)skin == null || skin == null || RebuiltFor == pivot.Pointer)
			{
				return;
			}
			Il2CppReferenceArray<Transform> bones = skin.bones;
			if (bones == null || bones.Length == 0)
			{
				return;
			}
			System.Collections.Generic.HashSet<string> seen = new System.Collections.Generic.HashSet<string>();
			List<(string, Vector3, Quaternion, Vector3)> list = new List<(string, Vector3, Quaternion, Vector3)>();
			for (int index = 0; index < bones.Length; index++)
			{
				Transform bone = bones[index];
				if ((object)bone == null || bone == null)
				{
					continue;
				}
				List<Transform> chain = new List<Transform>();
				Transform node = bone;
				while ((object)node != null && node != null && node.Pointer != pivot.Pointer)
				{
					chain.Add(node);
					node = node.parent;
				}
				if ((object)node == null || node == null)
				{
					log.Msg("hands: skeleton not saved - bone " + bone.name + " is not under the arms pivot");
					return;
				}
				chain.Reverse();
				string path = "";
				foreach (Transform part in chain)
				{
					path = ((path.Length == 0) ? part.name : (path + "/" + part.name));
					if (seen.Add(path))
					{
						part.GetLocalPositionAndRotation(out var p, out var r);
						list.Add((path, p, r, part.localScale));
					}
				}
			}
			List<string> lines = new List<string> { $"hold: {F(holdPosition.x)},{F(holdPosition.y)},{F(holdPosition.z)}|{F(holdRotation.x)},{F(holdRotation.y)},{F(holdRotation.z)},{F(holdRotation.w)}" };
			foreach (var (path2, p2, r2, sc) in list)
			{
				lines.Add($"node: {path2}|{F(p2.x)},{F(p2.y)},{F(p2.z)}|{F(r2.x)},{F(r2.y)},{F(r2.z)},{F(r2.w)}|{F(sc.x)},{F(sc.y)},{F(sc.z)}");
			}
			Directory.CreateDirectory(Path.GetDirectoryName(SkeletonFile));
			System.IO.File.WriteAllLines(SkeletonFile, lines);
			nodes = list;
			HoldPosition = holdPosition;
			HoldRotation = holdRotation;
			HoldKnown = true;
			log.Msg($"hands: arm skeleton saved for the hub ({list.Count} node(s))");
			foreach (string line in lines)
			{
				log.Msg("hands: skeleton " + line);
			}
		}
		catch (Exception ex)
		{
			log.Msg($"hands: skeleton not saved ({ex.GetType().Name}: {ex.Message})");
		}
	}

	private static bool LoadSkeleton()
	{
		if (nodes != null)
		{
			return true;
		}
		string[] saved = null;
		try
		{
			if (System.IO.File.Exists(SkeletonFile))
			{
				saved = System.IO.File.ReadAllLines(SkeletonFile);
			}
		}
		catch
		{
		}
		if (saved == null || !Parse(saved))
		{
			if (BuiltInSkeleton != null)
			{
				return Parse(BuiltInSkeleton);
			}
			return false;
		}
		return true;
	}

	private static bool Parse(IEnumerable<string> lines)
	{
		HoldKnown = false;
		try
		{
			List<(string, Vector3, Quaternion, Vector3)> list = new List<(string, Vector3, Quaternion, Vector3)>();
			foreach (string line in lines)
			{
				if (line.StartsWith("hold: ", StringComparison.Ordinal))
				{
					string text = line;
					string[] array = text.Substring(6, text.Length - 6).Split('|');
					HoldPosition = V3(array[0]);
					HoldRotation = Q(array[1]);
					HoldKnown = true;
				}
				else if (line.StartsWith("node: ", StringComparison.Ordinal))
				{
					string text = line;
					string[] parts = text.Substring(6, text.Length - 6).Split('|');
					list.Add((parts[0], V3(parts[1]), Q(parts[2]), V3(parts[3])));
				}
			}
			if (list.Count == 0 || !HoldKnown)
			{
				return false;
			}
			nodes = list;
			return true;
		}
		catch
		{
			return false;
		}
	}

	private static Vector3 V3(string text)
	{
		string[] v = text.Split(',');
		return new Vector3(float.Parse(v[0], Inv), float.Parse(v[1], Inv), float.Parse(v[2], Inv));
	}

	private static Quaternion Q(string text)
	{
		string[] v = text.Split(',');
		return new Quaternion(float.Parse(v[0], Inv), float.Parse(v[1], Inv), float.Parse(v[2], Inv), float.Parse(v[3], Inv));
	}

	internal static bool Rebuild(Transform pivot, MelonLogger.Instance log)
	{
		try
		{
			if (RebuiltFor == pivot.Pointer || !LoadSkeleton())
			{
				return false;
			}
			int made = 0;
			foreach (var (path, p, r, sc) in nodes)
			{
				if ((object)pivot.Find(path) == null)
				{
					int slash = path.LastIndexOf('/');
					Transform parent = ((slash < 0) ? pivot : pivot.Find(path.Substring(0, slash)));
					if ((object)parent == null)
					{
						return false;
					}
					string name;
					if (slash >= 0)
					{
						string text = path;
						int num = slash + 1;
						name = text.Substring(num, text.Length - num);
					}
					else
					{
						name = path;
					}
					Transform transform = new GameObject(name).transform;
					transform.SetParent(parent, worldPositionStays: false);
					transform.SetLocalPositionAndRotation(p, r);
					transform.localScale = sc;
					made++;
				}
			}
			RebuiltFor = pivot.Pointer;
			log.Msg($"hands: arm skeleton missing (game 1.4 hub); {made} node(s) made from the saved one");
			return true;
		}
		catch (Exception ex)
		{
			log.Msg($"hands: skeleton not made ({ex.GetType().Name}: {ex.Message})");
			return false;
		}
	}
}
