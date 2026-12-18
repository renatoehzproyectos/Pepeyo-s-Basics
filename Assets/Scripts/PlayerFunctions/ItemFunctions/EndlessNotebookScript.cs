using UnityEngine;

public class EndlessNotebookScript : MonoBehaviour
{
	private void Start()
	{
		gc = GameObject.Find("Game Controller").GetComponent<GameControllerScript>(); //Find the game controller object
		player = GameObject.Find("Player").GetComponent<Transform>(); //Find the player object
	}
	private void Update()
	{
		if (Input.GetMouseButtonDown(0) || Singleton<InputManager>.Instance.GetActionKeyDown(InputAction.Interact)) //If left clicked (or tapped)
		{
			Ray ray = MobileInput.AimRay(Camera.main);
			RaycastHit raycastHit;
			if (Physics.Raycast(ray, out raycastHit) && (raycastHit.transform.tag == "Notebook" & Vector3.Distance(player.position, transform.position) < openingDistance)) //If it is a notebook
			{
				gameObject.SetActive(false); //Disable the object being clicked
				gc.CollectNotebook(); //Collect the notebook
				learningGame.SetActive(true); //Activate the learning game
			}
		}
	}
	public float openingDistance;
	public GameControllerScript gc;
	public Transform player;
	public GameObject learningGame;
}
