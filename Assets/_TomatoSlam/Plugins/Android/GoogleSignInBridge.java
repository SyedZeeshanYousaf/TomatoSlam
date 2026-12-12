package com.gamebuzzz.tomatoslam;

import android.app.Activity;
import android.os.CancellationSignal;

import androidx.credentials.Credential;
import androidx.credentials.CredentialManager;
import androidx.credentials.CredentialManagerCallback;
import androidx.credentials.CustomCredential;
import androidx.credentials.GetCredentialRequest;
import androidx.credentials.GetCredentialResponse;
import androidx.credentials.exceptions.GetCredentialCancellationException;
import androidx.credentials.exceptions.GetCredentialException;
import androidx.credentials.exceptions.NoCredentialException;

import com.google.android.libraries.identity.googleid.GetSignInWithGoogleOption;
import com.google.android.libraries.identity.googleid.GoogleIdTokenCredential;
import com.unity3d.player.UnityPlayer;

import java.util.concurrent.Executors;

/**
 * "Sign in with Google" for Tomato Slam (Android Credential Manager).
 * Shows Google's account picker and sends the Google ID token back to Unity:
 *   UnitySendMessage(gameObject, "OnGoogleIdToken", token)   on success
 *   UnitySendMessage(gameObject, "OnGoogleError", "cancelled" / message)   on failure
 * Unity passes the token to Firebase Authentication (GoogleAuthProvider).
 */
public class GoogleSignInBridge {

    public static void signIn(final Activity activity, final String webClientId, final String gameObject) {
        try {
            GetSignInWithGoogleOption option = new GetSignInWithGoogleOption.Builder(webClientId).build();
            GetCredentialRequest request = new GetCredentialRequest.Builder().addCredentialOption(option).build();
            CredentialManager manager = CredentialManager.create(activity);

            manager.getCredentialAsync(activity, request, new CancellationSignal(), Executors.newSingleThreadExecutor(),
                new CredentialManagerCallback<GetCredentialResponse, GetCredentialException>() {
                    @Override
                    public void onResult(GetCredentialResponse response) {
                        Credential credential = response.getCredential();
                        if (credential instanceof CustomCredential
                                && GoogleIdTokenCredential.TYPE_GOOGLE_ID_TOKEN_CREDENTIAL.equals(credential.getType())) {
                            GoogleIdTokenCredential google = GoogleIdTokenCredential.createFrom(((CustomCredential) credential).getData());
                            UnityPlayer.UnitySendMessage(gameObject, "OnGoogleIdToken", google.getIdToken());
                        } else {
                            UnityPlayer.UnitySendMessage(gameObject, "OnGoogleError", "Unexpected credential type: " + credential.getType());
                        }
                    }

                    @Override
                    public void onError(GetCredentialException e) {
                        String msg;
                        if (e instanceof GetCredentialCancellationException) msg = "cancelled";
                        else if (e instanceof NoCredentialException) msg = "No Google account on this phone.";
                        else msg = e.getClass().getSimpleName() + ": " + e.getMessage();
                        UnityPlayer.UnitySendMessage(gameObject, "OnGoogleError", msg);
                    }
                });
        } catch (Exception e) {
            UnityPlayer.UnitySendMessage(gameObject, "OnGoogleError", e.getClass().getSimpleName() + ": " + e.getMessage());
        }
    }
}
