using SommyartGT.Vehicles;
using Unity.Cinemachine;
using UnityEngine;

namespace SommyartGT.Cameras
{
    /// <summary>
    /// Builds the Cinemachine cameras for one car: chase, far chase, bonnet, bumper and cockpit.
    /// Each player in split-screen gets its own rig on its own Cinemachine output channel, so
    /// the two players' cameras never mix. <see cref="Next"/> cycles the view (C / Y button).
    /// </summary>
    public class VehicleCameraRig : MonoBehaviour
    {
        public enum View { Chase, FarChase, Bonnet, Bumper, Cockpit }

        public static readonly string[] ViewNames = { "Chase", "Far Chase", "Bonnet", "Bumper", "Cockpit" };

        public float baseFov = 58f;
        public float speedFovGain = 12f;      // extra degrees at 80 m/s
        public View CurrentView { get; private set; }
        public Camera OutputCamera { get; private set; }

        private VehicleController _target;
        private readonly CinemachineCamera[] _cams = new CinemachineCamera[5];

        /// <summary>
        /// Creates the cameras. <paramref name="channel"/> 0 is Cinemachine's default channel;
        /// 1 and 2 are used for split-screen players.
        /// </summary>
        private int channelIndex;

        public void Setup(VehicleController target, Camera outputCamera, int channel, View startView = View.Chase)
        {
            _target = target;
            OutputCamera = outputCamera;
            channelIndex = channel;
            var outputChannel = channel <= 0 ? OutputChannels.Default : (OutputChannels)(1 << channel);

            var brain = outputCamera.GetComponent<CinemachineBrain>();
            if (brain == null) brain = outputCamera.gameObject.AddComponent<CinemachineBrain>();
            brain.ChannelMask = outputChannel;
            brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0.35f);

            Transform root = target.transform;
            Transform chase = Point(root, "CameraPoints/Chase", new Vector3(0f, 1.1f, 0f));
            Transform look = Point(root, "CameraPoints/LookAhead", new Vector3(0f, 0.9f, 3f));
            Transform bonnet = Point(root, "CameraPoints/Bonnet", new Vector3(0f, 1.12f, 0.6f));
            Transform bumper = Point(root, "CameraPoints/Bumper", new Vector3(0f, 0.55f, 2.3f));
            Transform cockpit = Point(root, "CameraPoints/Cockpit", new Vector3(-0.38f, 1.08f, 0.15f));

            _cams[(int)View.Chase] = Follow("Chase", chase, look, new Vector3(0f, 1.6f, -5.8f), outputChannel);
            _cams[(int)View.FarChase] = Follow("FarChase", chase, look, new Vector3(0f, 2.5f, -8.8f), outputChannel);
            _cams[(int)View.Bonnet] = Mounted("Bonnet", bonnet, outputChannel);
            _cams[(int)View.Bumper] = Mounted("Bumper", bumper, outputChannel);
            _cams[(int)View.Cockpit] = Mounted("Cockpit", cockpit, outputChannel);
            SetView(startView);
        }

        private static Transform Point(Transform root, string path, Vector3 fallback)
        {
            Transform t = root.Find(path);
            if (t != null) return t;
            // Prefabs made before these points existed: add them now.
            string[] parts = path.Split('/');
            Transform parent = root.Find(parts[0]);
            if (parent == null)
            {
                parent = new GameObject(parts[0]).transform;
                parent.SetParent(root, false);
            }
            t = new GameObject(parts[1]).transform;
            t.SetParent(parent, false);
            t.localPosition = fallback;
            return t;
        }

        private CinemachineCamera Follow(string name, Transform follow, Transform look, Vector3 offset, OutputChannels channel)
        {
            CinemachineCamera cam = NewCamera(name, channel);
            cam.Follow = follow;
            cam.LookAt = look;
            var body = cam.gameObject.AddComponent<CinemachineFollow>();
            body.FollowOffset = offset;
            body.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.LockToTargetWithWorldUp;
            body.TrackerSettings.PositionDamping = new Vector3(0.25f, 0.35f, 0.18f);
            body.TrackerSettings.RotationDamping = new Vector3(0f, 1.1f, 0f);
            var aim = cam.gameObject.AddComponent<CinemachineRotationComposer>();
            aim.Damping = new Vector2(0.15f, 0.15f);
            return cam;
        }

        private CinemachineCamera Mounted(string name, Transform mount, OutputChannels channel)
        {
            CinemachineCamera cam = NewCamera(name, channel);
            cam.Follow = mount;
            cam.gameObject.AddComponent<CinemachineHardLockToTarget>();
            cam.gameObject.AddComponent<CinemachineRotateWithFollowTarget>();
            return cam;
        }

        private CinemachineCamera NewCamera(string name, OutputChannels channel)
        {
            var go = new GameObject("CM " + name);
            go.transform.SetParent(transform, false);
            var cam = go.AddComponent<CinemachineCamera>();
            go.AddComponent<CameraShakeExtension>();
            cam.OutputChannel = channel;
            cam.Lens.FieldOfView = baseFov;
            cam.Lens.NearClipPlane = 0.05f;
            cam.Lens.FarClipPlane = 1500f;
            go.SetActive(false);
            return cam;
        }

        public void SetView(View view)
        {
            CurrentView = view;
            for (int i = 0; i < _cams.Length; i++)
            {
                if (_cams[i] != null) _cams[i].gameObject.SetActive(i == (int)view);
            }
        }

        public void Next() => SetView((View)(((int)CurrentView + 1) % _cams.Length));

        private void LateUpdate()
        {
            if (_target == null) return;
            if (channelIndex <= 0) CameraShake.Decay(Time.deltaTime);   // one rig decays the shared shake
            CinemachineCamera active = _cams[(int)CurrentView];
            if (active == null) return;
            float speed = _target.Body != null ? _target.Body.linearVelocity.magnitude : 0f;
            float fov = baseFov + speedFovGain * Mathf.Clamp01(speed / 80f);
            if (CurrentView == View.Cockpit) fov -= 4f;
            active.Lens.FieldOfView = Mathf.Lerp(active.Lens.FieldOfView, fov, Time.deltaTime * 2f);
        }
    }
}
