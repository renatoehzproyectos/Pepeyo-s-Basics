using UnityEngine;
using UnityEngine.SceneManagement;

public class ExitTriggerScript : MonoBehaviour
{
	private void OnTriggerEnter(Collider other)
	{
		if (gc.notebooks >= gc.requiredNotebooks & other.tag == "Player")
		{
			if (gc.failedNotebooks >= gc.requiredNotebooks && gc.requiredNotebooks > 0) //If the player got all the problems wrong on all the 7 notebooks
			{
				SceneManager.LoadScene(SecretScene); //Go to the secret ending
			}
			else
			{
				SceneManager.LoadScene(ResultsScene); //Go to the win screen
			}
		}
	}
	public GameControllerScript gc;
	public string ResultsScene;
	public string SecretScene;
}
