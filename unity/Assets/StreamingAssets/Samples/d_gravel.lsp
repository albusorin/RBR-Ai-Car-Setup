(("CarSetup"
 Car ("Car"
	MaxSteeringLock                1.35
	FrontRollBarStiffness          22000.0
	RearRollBarStiffness           28000.0
 )

 Drive (":-D"
	FrontDiffMaxTorque             350.0
	CenterDiffMaxTorque            650.0
	RearDiffMaxTorque              500.0
	MaxBrakePressureFront          7000000
	MaxBrakePressureRear           5000000
	GearId0                        1
	GearId1                        2
	GearId2                        3
	GearId3                        4
	GearId4                        5
	GearId5                        6
	GearId6                        7
	GearId7                        8
	FinalDriveId                   9
	DropGearId                     11
 )

 Engine (":-D"
	Dummy                          0
 )

 VehicleControlUnit (":-D"
	CenterDiffHandbrakeRelease     0.6
	LeftFootBrakeThreshold         0.15

	CenterDiffThrottle_00          0.0
	CenterDiffThrottle_01          0.05
	CenterDiffThrottle_02          0.15
	CenterDiffThrottle_03          0.3
	CenterDiffThrottle_04          0.4
	CenterDiffThrottle_05          0.55
	CenterDiffThrottle_06          0.65
	CenterDiffThrottle_07          0.8
	CenterDiffThrottle_08          0.9
	CenterDiffThrottle_09          1.0
	CenterDiffThrottle_10          1.0

	CenterDiffBrake_00             0.0
	CenterDiffBrake_01             0.15
	CenterDiffBrake_02             0.3
	CenterDiffBrake_03             0.45
	CenterDiffBrake_04             0.6
	CenterDiffBrake_05             0.75
	CenterDiffBrake_06             0.9
	CenterDiffBrake_07             1.0
	CenterDiffBrake_08             1.0
	CenterDiffBrake_09             1.0
	CenterDiffBrake_10             1.0

	CenterSpeedMapVelocity_00      0.0    CenterSpeedMapFactor_00    0.0
	CenterSpeedMapVelocity_01      5.0    CenterSpeedMapFactor_01    0.05
	CenterSpeedMapVelocity_02      10.0   CenterSpeedMapFactor_02    0.15
	CenterSpeedMapVelocity_03      15.0   CenterSpeedMapFactor_03    0.25
	CenterSpeedMapVelocity_04      20.0   CenterSpeedMapFactor_04    0.35
	CenterSpeedMapVelocity_05      25.0   CenterSpeedMapFactor_05    0.5
	CenterSpeedMapVelocity_06      30.0   CenterSpeedMapFactor_06    0.6
	CenterSpeedMapVelocity_07      35.0   CenterSpeedMapFactor_07    0.75
	CenterSpeedMapVelocity_08      40.0   CenterSpeedMapFactor_08    0.85
	CenterSpeedMapVelocity_09      45.0   CenterSpeedMapFactor_09    0.95
	CenterSpeedMapVelocity_10      50.0   CenterSpeedMapFactor_10    1.0

	LFCenterDiffThrottle_00        0.0
	LFCenterDiffThrottle_01        0.05
	LFCenterDiffThrottle_02        0.1
	LFCenterDiffThrottle_03        0.2
	LFCenterDiffThrottle_04        0.3
	LFCenterDiffThrottle_05        0.45
	LFCenterDiffThrottle_06        0.6
	LFCenterDiffThrottle_07        0.7
	LFCenterDiffThrottle_08        0.8
	LFCenterDiffThrottle_09        0.9
	LFCenterDiffThrottle_10        1.0

	LFCenterDiffBrake_00           0.0
	LFCenterDiffBrake_01           0.0
	LFCenterDiffBrake_02           0.05
	LFCenterDiffBrake_03           0.15
	LFCenterDiffBrake_04           0.25
	LFCenterDiffBrake_05           0.4
	LFCenterDiffBrake_06           0.55
	LFCenterDiffBrake_07           0.7
	LFCenterDiffBrake_08           0.85
	LFCenterDiffBrake_09           0.95
	LFCenterDiffBrake_10           1.0

	LFCenterSpeedMapVelocity_00    0.0    LFCenterSpeedMapFactor_00  0.0
	LFCenterSpeedMapVelocity_01    5.0    LFCenterSpeedMapFactor_01  0.05
	LFCenterSpeedMapVelocity_02    10.0   LFCenterSpeedMapFactor_02  0.1
	LFCenterSpeedMapVelocity_03    15.0   LFCenterSpeedMapFactor_03  0.2
	LFCenterSpeedMapVelocity_04    20.0   LFCenterSpeedMapFactor_04  0.3
	LFCenterSpeedMapVelocity_05    25.0   LFCenterSpeedMapFactor_05  0.4
	LFCenterSpeedMapVelocity_06    30.0   LFCenterSpeedMapFactor_06  0.55
	LFCenterSpeedMapVelocity_07    35.0   LFCenterSpeedMapFactor_07  0.65
	LFCenterSpeedMapVelocity_08    40.0   LFCenterSpeedMapFactor_08  0.8
	LFCenterSpeedMapVelocity_09    45.0   LFCenterSpeedMapFactor_09  0.9
	LFCenterSpeedMapVelocity_10    50.0   LFCenterSpeedMapFactor_10  1.0

	FrontDiffThrottle_00           0.0
	FrontDiffThrottle_01           0.05
	FrontDiffThrottle_02           0.1
	FrontDiffThrottle_03           0.2
	FrontDiffThrottle_04           0.3
	FrontDiffThrottle_05           0.4
	FrontDiffThrottle_06           0.5
	FrontDiffThrottle_07           0.6
	FrontDiffThrottle_08           0.7
	FrontDiffThrottle_09           0.8
	FrontDiffThrottle_10           0.9

	FrontDiffBrake_00              0.0
	FrontDiffBrake_01              0.05
	FrontDiffBrake_02              0.1
	FrontDiffBrake_03              0.15
	FrontDiffBrake_04              0.25
	FrontDiffBrake_05              0.35
	FrontDiffBrake_06              0.45
	FrontDiffBrake_07              0.55
	FrontDiffBrake_08              0.65
	FrontDiffBrake_09              0.75
	FrontDiffBrake_10              0.85

	FrontSpeedMapVelocity_00       0.0    FrontSpeedMapFactor_00     0.0
	FrontSpeedMapVelocity_01       5.0    FrontSpeedMapFactor_01     0.0
	FrontSpeedMapVelocity_02       10.0   FrontSpeedMapFactor_02     0.05
	FrontSpeedMapVelocity_03       15.0   FrontSpeedMapFactor_03     0.1
	FrontSpeedMapVelocity_04       20.0   FrontSpeedMapFactor_04     0.15
	FrontSpeedMapVelocity_05       25.0   FrontSpeedMapFactor_05     0.25
	FrontSpeedMapVelocity_06       30.0   FrontSpeedMapFactor_06     0.35
	FrontSpeedMapVelocity_07       35.0   FrontSpeedMapFactor_07     0.45
	FrontSpeedMapVelocity_08       40.0   FrontSpeedMapFactor_08     0.55
	FrontSpeedMapVelocity_09       45.0   FrontSpeedMapFactor_09     0.65
	FrontSpeedMapVelocity_10       50.0   FrontSpeedMapFactor_10     0.75

	RearDiffThrottle_00            0.0
	RearDiffThrottle_01            0.1
	RearDiffThrottle_02            0.2
	RearDiffThrottle_03            0.35
	RearDiffThrottle_04            0.5
	RearDiffThrottle_05            0.6
	RearDiffThrottle_06            0.7
	RearDiffThrottle_07            0.8
	RearDiffThrottle_08            0.9
	RearDiffThrottle_09            0.95
	RearDiffThrottle_10            1.0

	RearDiffBrake_00               0.0
	RearDiffBrake_01               0.2
	RearDiffBrake_02               0.35
	RearDiffBrake_03               0.5
	RearDiffBrake_04               0.65
	RearDiffBrake_05               0.8
	RearDiffBrake_06               0.9
	RearDiffBrake_07               0.95
	RearDiffBrake_08               1.0
	RearDiffBrake_09               1.0
	RearDiffBrake_10               1.0

	RearSpeedMapVelocity_00        0.0    RearSpeedMapFactor_00      1.0
	RearSpeedMapVelocity_01        5.0    RearSpeedMapFactor_01      1.0
	RearSpeedMapVelocity_02        10.0   RearSpeedMapFactor_02      0.95
	RearSpeedMapVelocity_03        15.0   RearSpeedMapFactor_03      0.9
	RearSpeedMapVelocity_04        20.0   RearSpeedMapFactor_04      0.85
	RearSpeedMapVelocity_05        25.0   RearSpeedMapFactor_05      0.8
	RearSpeedMapVelocity_06        30.0   RearSpeedMapFactor_06      0.75
	RearSpeedMapVelocity_07        35.0   RearSpeedMapFactor_07      0.65
	RearSpeedMapVelocity_08        40.0   RearSpeedMapFactor_08      0.55
	RearSpeedMapVelocity_09        45.0   RearSpeedMapFactor_09      0.45
	RearSpeedMapVelocity_10        50.0   RearSpeedMapFactor_10      0.35
 )

 WheelLF (":-D"
	TopMountSlot                   4
	vecTopMountPosition            +0.55 -2.550 +0.72
	SteeringRodLength              +0.3425
	StrutPlatformHeight            0.020000
	WheelAxisInclination           -0.05
 )

 WheelRF (":-D"
	TopMountSlot                   4
	vecTopMountPosition            -0.55 -2.550 +0.72
	SteeringRodLength              +0.3425
	StrutPlatformHeight            0.020000
	WheelAxisInclination           -0.05
 )

 WheelLB (":-D"
	TopMountSlot                   1
	vecTopMountPosition            +0.57 +0.000 +0.76
	SteeringRodLength              +0.4480
	StrutPlatformHeight            0.035000
	WheelAxisInclination           -0.02
 )

 WheelRB (":-D"
	TopMountSlot                   1
	vecTopMountPosition            -0.57 +0.000 +0.76
	SteeringRodLength              +0.4480
	StrutPlatformHeight            0.035000
	WheelAxisInclination           -0.02
 )

 SpringDamperLF (":-D"
	SpringLength                   0.32
	SpringStiffness                50000
	HelperSpringMinLength          0.025
	HelperSpringLength             0.06
	HelperSpringStiffness          12000
	DampingBump                    5600
	DampingRebound                 5200
	BumpHighSpeedBreak             1.2
	DampingBumpHighSpeed           8400
 )

 SpringDamperRF (":-D"
	SpringLength                   0.32
	SpringStiffness                50000
	HelperSpringMinLength          0.025
	HelperSpringLength             0.06
	HelperSpringStiffness          12000
	DampingBump                    5600
	DampingRebound                 5200
	BumpHighSpeedBreak             1.2
	DampingBumpHighSpeed           8400
 )

 SpringDamperLB (":-D"
	SpringLength                   0.32
	SpringStiffness                45000
	HelperSpringMinLength          0.025
	HelperSpringLength             0.06
	HelperSpringStiffness          12000
	DampingBump                    4800
	DampingRebound                 5400
	BumpHighSpeedBreak             1.2
	DampingBumpHighSpeed           7400
 )

 SpringDamperRB (":-D"
	SpringLength                   0.32
	SpringStiffness                45000
	HelperSpringMinLength          0.025
	HelperSpringLength             0.06
	HelperSpringStiffness          12000
	DampingBump                    4800
	DampingRebound                 5400
	BumpHighSpeedBreak             1.2
	DampingBumpHighSpeed           7400
 )

 TyreLF (":-D"
	Pressure                       220000
 )

 TyreRF (":-D"
	Pressure                       220000
 )

 TyreLB (":-D"
	Pressure                       220000
 )

 TyreRB (":-D"
	Pressure                       220000
 )

))
