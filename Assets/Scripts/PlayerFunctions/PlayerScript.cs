using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using Pepeyo.Modding;

public class PlayerScript : MonoBehaviour
{
	private void Start()
	{
		if (PlayerPrefs.GetInt("AnalogMove") == 1)
		{
			sensitivityActive = true;
		}
		height = transform.position.y;
		stamina = maxStamina;
		playerRotation = transform.rotation;
		mouseSensitivity = PlayerPrefs.GetFloat("MouseSensitivity");
		principalBugFixer = 1;
		flipaturn = 1f;
	}
	private void Update()
	{
		transform.position = new Vector3(transform.position.x, height, transform.position.z);
		MouseMove();
		PlayerMove();
		StaminaCheck();
		GuiltCheck();
		if (cc.velocity.magnitude > 0f)
		{
			gc.LockMouse();
		}
		if (jumpRope & (transform.position - frozenPosition).magnitude >= jumpRopeBreakDistance) // If the player moves, deactivate the jumprope minigame
		{
			DeactivateJumpRope();
		}
		if (sweepingFailsave > 0f)
		{
			sweepingFailsave -= Time.deltaTime;
		}
		else
		{
			sweeping = false;
			hugging = false;
		}
	}
	private void MouseMove()
	{
		playerRotation.eulerAngles = new Vector3(playerRotation.eulerAngles.x, playerRotation.eulerAngles.y, fliparoo);
		float yaw = MobileInput.Enabled ? 0f : Input.GetAxis("Mouse X") * mouseSensitivity; // touch devices use drag-look
		yaw += MobileInput.ConsumeLookYaw();
		playerRotation.eulerAngles = playerRotation.eulerAngles + Vector3.up * yaw * Time.timeScale * flipaturn;
		transform.rotation = playerRotation;
	}
	private void PlayerMove()
	{
		Vector3 movement = Vector3.zero;
		Vector3 lateralMovement = Vector3.zero;
		if (Singleton<InputManager>.Instance.GetActionKey(InputAction.MoveForward)) movement = transform.forward;
		if (Singleton<InputManager>.Instance.GetActionKey(InputAction.MoveBackward)) movement = -transform.forward;
		if (Singleton<InputManager>.Instance.GetActionKey(InputAction.MoveLeft)) lateralMovement = -transform.right;
		if (Singleton<InputManager>.Instance.GetActionKey(InputAction.MoveRight)) lateralMovement = transform.right;
		bool analog = sensitivityActive;
		if (MobileInput.StickActive) //Virtual joystick: analog direction + speed
		{
			movement = transform.forward * MobileInput.Move.y;
			lateralMovement = transform.right * MobileInput.Move.x;
			analog = true;
		}
		if (stamina > 0f)
		{
			if (Singleton<InputManager>.Instance.GetActionKey(InputAction.Run))
			{
				playerSpeed = runSpeed;
				sensitivity = 1f;
				if (cc.velocity.magnitude > 0.1f & !hugging & !sweeping)
				{
					ResetGuilt("running", runGuilt);
				}
			}
			else
			{
				playerSpeed = walkSpeed;
				if (analog)
				{
					sensitivity = Mathf.Clamp((movement + lateralMovement).magnitude, 0f, 1f);
				}
				else
				{
					sensitivity = 1f;
				}
			}
		}
		else
		{
			playerSpeed = walkSpeed;
			if (analog)
			{
				sensitivity = Mathf.Clamp((lateralMovement + movement).magnitude, 0f, 1f);
			}
			else
			{
				sensitivity = 1f;
			}
		}
		isRunning = playerSpeed == runSpeed && cc.velocity.magnitude > 0.1f;
		playerSpeed *= Time.deltaTime;
		moveDirection = (movement + lateralMovement).normalized * playerSpeed * sensitivity;
		if (!(!jumpRope & !sweeping & !hugging))
		{
			if (sweeping && !bootsActive)
			{
				moveDirection = gottaSweep.velocity * Time.deltaTime + moveDirection * sweepSlowFactor;
			}
			else if (hugging && !bootsActive)
			{
				moveDirection = (firstPrize.velocity * hugSpeedFactor * Time.deltaTime + (new Vector3(firstPrizeTransform.position.x, height, firstPrizeTransform.position.z) + new Vector3((float)Mathf.RoundToInt(firstPrizeTransform.forward.x), 0f, (float)Mathf.RoundToInt(firstPrizeTransform.forward.z)) * hugDistance - transform.position)) * (float)principalBugFixer;
			}
			else if (jumpRope)
			{
				moveDirection = new Vector3(0f, 0f, 0f);
			}
		}
		cc.Move(moveDirection);
	}
	private void StaminaCheck()
	{
		if (cc.velocity.magnitude > 0.1f)
		{
			if (Singleton<InputManager>.Instance.GetActionKey(InputAction.Run) & stamina > 0f)
			{
				stamina -= staminaRate * Time.deltaTime;
			}
			if (stamina < 0f & stamina > exhaustedFloor)
			{
				stamina = exhaustedFloor;
			}
		}
		else if (stamina < maxStamina)
		{
			stamina += staminaRate * Time.deltaTime;
		}
		staminaBar.value = stamina / maxStamina * 100f;
	}
	[System.NonSerialized] public bool catchDisabled; // set by the "catch ends the game" rule action
	private void OnTriggerEnter(Collider other)
	{
		if (other.transform.name == "Baldi" & !gc.debugMode & !catchDisabled)
		{
			gameOver = true;
			RenderSettings.skybox = blackSky; //Sets the skybox black
			StartCoroutine(KeepTheHudOff()); //Hides the Hud
		}
		else if (other.transform.name == "Playtime" & !jumpRope & playtime.playCool <= 0f)
		{
			ActivateJumpRope();
		}
	}
	public IEnumerator KeepTheHudOff()
	{
		while (gameOver)
		{
			hud.enabled = false;
			jumpRopeScreen.SetActive(false);
			yield return new WaitForEndOfFrame();
		}
		yield break;
	}
	private void OnTriggerStay(Collider other)
	{
		if (other.transform.name == "Gotta Sweep")
		{
			sweeping = true;
			sweepingFailsave = 1f;
		}
		else if (other.transform.name == "1st Prize" & firstPrize.velocity.magnitude > 5f)
		{
			hugging = true;
			sweepingFailsave = 1f;
		}
	}
	private void OnTriggerExit(Collider other)
	{
		if (other.transform.name == "Office Trigger")
		{
			ResetGuilt("escape", door.lockTime);
		}
		else if (other.transform.name == "Gotta Sweep")
		{
			sweeping = false;
		}
		else if (other.transform.name == "1st Prize")
		{
			hugging = false;
		}
	}
	public void ResetGuilt(string type, float amount)
	{
		if (amount >= guilt)
		{
			guilt = amount;
			guiltType = type;
		}
	}
	private void GuiltCheck()
	{
		if (guilt > 0f)
		{
			guilt -= Time.deltaTime;
		}
	}
	public void ActivateJumpRope()
	{
		jumpRopeScreen.SetActive(true);
		jumpRope = true;
		frozenPosition = transform.position;
	}
	public void DeactivateJumpRope()
	{
		jumpRopeScreen.SetActive(false);
		jumpRope = false;
	}
	public void ActivateBoots()
	{
		bootsActive = true;
		StartCoroutine(BootTimer());
	}
	private IEnumerator BootTimer()
	{
		float time = bootsDuration;
		while (time > 0f)
		{
			time -= Time.deltaTime;
			yield return null;
		}
		bootsActive = false;
		yield break;
	}
	public GameControllerScript gc;
	public BaldiScript baldi;
	public DoorScript door;
	public PlaytimeScript playtime;
	public bool gameOver;
	public bool jumpRope;
	public bool sweeping;
	public bool hugging;
	public bool bootsActive;
	public int principalBugFixer;
	public float sweepingFailsave;
	public float fliparoo;
	public float flipaturn;
	private Quaternion playerRotation;
	public Vector3 frozenPosition;
	private bool sensitivityActive;
	private float sensitivity;
	public float mouseSensitivity;
	[Expose("Walk speed", Min = 0f, Max = 500f, Group = "Player")]
	public float walkSpeed;
	[Expose("Run speed", Min = 0f, Max = 500f, Group = "Player")]
	public float runSpeed;
	[Header("Behaviour (editable in the Studio > GAME)")]
	public bool isRunning;                  // true while moving at run speed (read by the camera effects)
	public float runGuilt = 0.1f;           // how much guilt running adds each time
	public float sweepSlowFactor = 0.3f;    // how much of your speed is left while Gotta Sweep pushes you
	public float hugSpeedFactor = 1.2f;     // how fast 1st Prize drags you
	public float hugDistance = 3f;          // how far in front of 1st Prize you are held
	public float exhaustedFloor = -5f;      // how low stamina falls when you run out (you wait until it climbs back to 0)
	public float jumpRopeBreakDistance = 1f;// how far you can be pushed before the jump rope game ends
	public float bootsDuration = 15f;       // seconds the Big Boots last
	[Expose("Slow speed", Min = 0f, Max = 500f, Group = "Player")]
	public float slowSpeed;
	[Expose("Max stamina", Min = 1f, Max = 10000f, Group = "Player")]
	public float maxStamina;
	[Expose("Stamina rate", Min = 0f, Max = 1000f, Group = "Player")]
	public float staminaRate;
	public float guilt;
	public float initGuilt;
	private Vector3 moveDirection;
	private float playerSpeed;
	public float stamina;
	public CharacterController cc;
	public NavMeshAgent gottaSweep;
	public NavMeshAgent firstPrize;
	public Transform firstPrizeTransform;
	public Slider staminaBar;
	public float db;
	public string guiltType;
	public GameObject jumpRopeScreen;
	public float height;
	public Material blackSky;
	public Canvas hud;
}
