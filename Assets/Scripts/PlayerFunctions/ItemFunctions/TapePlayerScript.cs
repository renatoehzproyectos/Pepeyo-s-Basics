using UnityEngine;

public class TapePlayerScript : MonoBehaviour
{
	public float tapeSeconds = 30f;   // how long Baldi cannot hear after the tape plays
	private void Start()
	{
		audioDevice = GetComponent<AudioSource>();
	}
	private void Update()
	{
		if (audioDevice.isPlaying & Time.timeScale == 0f)
		{
			audioDevice.Pause();
		}
		else if (Time.timeScale > 0f & baldi.antiHearingTime > 0f)
		{
			audioDevice.UnPause();
		}
	}
	public void Play()
	{
		sprite.sprite = closedSprite;
		audioDevice.Play();
		if (baldi.isActiveAndEnabled) baldi.ActivateAntiHearing(tapeSeconds);
	}
	public Sprite closedSprite;
	public SpriteRenderer sprite;
	public BaldiScript baldi;
	private AudioSource audioDevice;
}
