using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Pepeyo.Modding;

public class BaldiScript : MonoBehaviour
{
	private void OnEnable()
	{
		if (isClone && !clones.Contains(this))
		{
			clones.Add(this);
		}
	}
	private void OnDisable()
	{
		clones.Remove(this);
	}
	private void Start()
	{
		baldiAudio = GetComponent<AudioSource>(); //Get The Baldi Audio Source(Used mostly for the slap sound)
		agent = GetComponent<NavMeshAgent>(); //Get the Nav Mesh Agent
		timeToMove = baseTime; //Sets timeToMove to baseTime
		Wander(); //Start wandering
		if (PlayerPrefs.GetInt("Rumble") == 1)
		{
			rumble = true;
		}
	}
	private void Update()
	{
		if (timeToMove > 0f) //If timeToMove is greater then 0, decrease it
		{
			timeToMove -= 1f * Time.deltaTime;
		}
		else
		{
			Move(); //Start moving
		}
		if (coolDown > 0f) //If coolDown is greater then 0, decrease it
		{
			coolDown -= 1f * Time.deltaTime;
		}
		if (baldiTempAnger > 0f) //Slowly decrease Baldi's temporary anger over time.
		{
			baldiTempAnger -= tempAngerDecay * Time.deltaTime;
		}
		else
		{
			baldiTempAnger = 0f; //Cap its lowest value at 0
		}
		if (antiHearingTime > 0f) //Decrease antiHearingTime, then when it runs out stop the effects of the antiHearing tape
		{
			antiHearingTime -= Time.deltaTime;
		}
		else
		{
			antiHearing = false;
		}
		if (endless) //Only activate if the player is playing on endless mode
		{
			if (timeToAnger > 0f) //Decrease the timeToAnger
			{
				timeToAnger -= 1f * Time.deltaTime;
			}
			else
			{
				timeToAnger = angerFrequency; //Set timeToAnger to angerFrequency
				GetAngry(angerRate); //Get angry based on angerRate
				angerRate += angerRateRate; //Increase angerRate for next time
			}
		}
	}
	private void FixedUpdate()
	{
		if (moveFrames > 0f) //Move for a certain amount of frames, and then stop moving.(Ruler slapping)
		{
			moveFrames -= 1f;
			agent.speed = speed;
		}
		else
		{
			agent.speed = 0f;
		}
		Vector3 direction = player.position - transform.position; 
		RaycastHit raycastHit;
		if (Physics.Raycast(transform.position + Vector3.up * sightHeight, direction, out raycastHit, float.PositiveInfinity, 769, QueryTriggerInteraction.Ignore) & raycastHit.transform.tag == "Player") //Create a raycast, if the raycast hits the player, Baldi can see the player
		{
			db = true;
			TargetPlayer(); //Start attacking the player
		}
		else
		{
			db = false;
		}
	}
	private void Wander()
	{
		wanderer.GetNewTarget(); //Get a new location
		agent.SetDestination(wanderTarget.position); //Head towards the position of the wanderTarget object
		coolDown = repathTime; //Set the cooldown
		currentPriority = 0f;
	}
	public void TargetPlayer()
	{
		agent.SetDestination(player.position); //Target the player
		coolDown = repathTime;
		currentPriority = 0f;
	}
	private void Move()
	{
		if (transform.position == previous & coolDown < 0f) // If Baldi reached his destination, start wandering
		{
			Wander();
		}
		moveFrames = slapFrames;
		timeToMove = baldiWait - baldiTempAnger;
		previous = transform.position; // Set previous to Baldi's current location
		baldiAudio.PlayOneShot(slap); //Play the slap sound
		baldiAnimator.SetTrigger("slap"); // Play the slap animation
		if (rumble)
		{
			float num = Vector3.Distance(transform.position, player.position);
			if (num < vibrationDistance)
			{
				float motorLevel = 1f - num / vibrationDistance;
			}
		}
	}
	public void GetAngry(float value)
	{
		if (!isClone) //Clones made by mods copy everything the original Baldi feels
		{
			for (int i = 0; i < clones.Count; i++)
		{
			clones[i].GetAngry(value);
		}
		}
		baldiAnger += value; // Increase Baldi's anger by the value provided
		if (baldiAnger < minAnger) //Cap Baldi anger at a minimum
		{
			baldiAnger = minAnger;
		}
		baldiWait = -waitMax * baldiAnger / (baldiAnger + 2f / baldiSpeedScale) + waitMax; //Some formula I don't understand.
	}
	public void GetTempAngry(float value)
	{
		if (!isClone) //Clones made by mods copy everything the original Baldi feels
		{
			for (int i = 0; i < clones.Count; i++)
		{
			clones[i].GetTempAngry(value);
		}
		}
		baldiTempAnger += value; //Increase Baldi's Temporary Anger
	}
	public void Hear(Vector3 soundLocation, float priority)
	{
		if (!isClone) //Clones made by mods copy everything the original Baldi feels
		{
			for (int i = 0; i < clones.Count; i++)
		{
			clones[i].Hear(soundLocation, priority);
		}
		}
		if (!antiHearing && priority >= currentPriority) //If anti-hearing is not active and the priority is greater then the priority of the current sound
		{
			agent.SetDestination(soundLocation); //Go to that sound
			currentPriority = priority; //Set the current priority to the priority
		}
	}
	public void ActivateAntiHearing(float t)
	{
		if (!isClone) //Clones made by mods copy everything the original Baldi feels
		{
			for (int i = 0; i < clones.Count; i++)
		{
			clones[i].ActivateAntiHearing(t);
		}
		}
		Wander(); //Start wandering
		antiHearing = true; //Set the antihearing variable to true for other scripts
		antiHearingTime = t; //Set the time the tape's effect on baldi will last
	}
	public bool isClone;
	[Header("Behaviour (editable in the Studio > GAME)")]
	public float tempAngerDecay = 0.02f;   // how fast the temporary anger from wrong answers wears off, per second
	public float repathTime = 1f;          // seconds before he can choose a new destination
	public float slapFrames = 10f;         // how many physics frames he walks after each ruler slap
	public float minAnger = 0.5f;          // his anger can never go below this
	public float waitMax = 3f;             // seconds between slaps when his anger is 0 (it shrinks as he gets angrier)
	public float sightHeight = 2f;         // height the "can I see the player" ray starts from
	private static readonly List<BaldiScript> clones = new List<BaldiScript>();
	public bool db;
	[Expose("Base time", Min = 0f, Max = 60f, Group = "Baldi")]
	public float baseTime;
	[Expose("Speed", Min = 0f, Max = 500f, Group = "Baldi")]
	public float speed;
	public float timeToMove;
	public float baldiAnger;
	public float baldiTempAnger;
	public float baldiWait;
	[Expose("Speed scale", Min = 0.1f, Max = 20f, Group = "Baldi")]
	public float baldiSpeedScale;
	private float moveFrames;
	private float currentPriority;
	public bool antiHearing;
	public float antiHearingTime;
	[Expose("Vibration distance", Min = 0f, Max = 200f, Group = "Baldi")]
	public float vibrationDistance;
	[Expose("Anger rate", Min = -5f, Max = 5f, Group = "Baldi")]
	public float angerRate;
	[Expose("Anger rate growth", Min = -1f, Max = 1f, Group = "Baldi")]
	public float angerRateRate;
	[Expose("Anger frequency (s)", Min = 1f, Max = 600f, Group = "Baldi")]
	public float angerFrequency;
	public float timeToAnger;
	public bool endless;
	public Transform player;
	public Transform wanderTarget;
	public AILocationSelectorScript wanderer;
	private AudioSource baldiAudio;
	public AudioClip slap;
	public Animator baldiAnimator;
	public float coolDown;
	private Vector3 previous;
	private bool rumble;
	private NavMeshAgent agent;
}
