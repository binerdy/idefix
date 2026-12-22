# profile-settings Specification

## Purpose
Keep personal configuration local and protected, separated into who the user is (Profile) and how the app behaves (Settings).

## Requirements

### Requirement: Protected local storage
Profile and settings SHALL be stored locally and encrypted with Windows DPAPI for the current user, in `%LOCALAPPDATA%\Idefix.Data` together with chats and logs. This folder SHALL be separate from the program folder `%LOCALAPPDATA%\Idefix`, so that uninstalling never deletes user data; data found in the program folder from earlier versions is moved once without overwriting anything. `IDEFIX_DATA_DIR` MAY override the storage folder for development.

#### Scenario: Uninstall keeps chats
- **WHEN** Idefix is uninstalled and installed again
- **THEN** the profile and all chats are still there

#### Scenario: API key is not stored in plain text
- **WHEN** the profile with an API key is saved
- **THEN** the key cannot be found in the stored file

### Requirement: Profile tab
The Profile tab SHALL contain first name, root folder (directory picker), LLM provider, endpoint, API key, chat model, context window (tokens) and pre-prompt.

#### Scenario: Greeting uses the first name
- **WHEN** the first name is "Anna"
- **THEN** the empty chat greets with "Hallo Anna, was schauen wir uns heute an."

### Requirement: Model discovery
The system SHALL list available models from the provider's OpenAI-compatible `/models` endpoint, including local Ollama models.

#### Scenario: Ollama models are offered
- **WHEN** the user clicks "Modelle suchen" with an Ollama endpoint
- **THEN** the installed models appear in the model pickers

### Requirement: API key is mandatory
Every provider, Ollama included, SHALL require a non-empty API key before chats can run.

#### Scenario: Missing key keeps setup mode
- **WHEN** no API key is entered
- **THEN** the app shows the setup hint and does not start indexing

### Requirement: Search mode
The Profile tab SHALL offer the search mode "Keywords" (default) or "Keywords and meaning" and, for the latter, an embedding model. Models whose id contains "embed" are offered as embedding models and kept out of the chat model list. While search by meaning is on, the retired-model warning also covers the embedding model.

#### Scenario: Embedding model suggested
- **WHEN** the provider lists `chat-large` and `text-embed-small`
- **THEN** `chat-large` is offered as chat model and `text-embed-small` as embedding model

### Requirement: Reading images and scans
The Profile tab SHALL offer "Read images and scans", off by default, and an optional model for it; without one the chat model is used. The hint SHALL state that page images are sent to the provider. Models whose id contains "ocr" are kept out of the chat model list and offered for images. While the setting is on, the retired-model warning also covers this model. Switching it off SHALL stop a running read.

#### Scenario: Text recognition model suggested
- **WHEN** the provider lists `chat-large` and `scan-ocr`
- **THEN** `scan-ocr` is offered as model for images but not as chat model

### Requirement: Settings tab
The Settings tab SHALL contain language (System, English, Deutsch (Schweiz)) and the nightly-build opt-in. Language applies immediately. The theme follows daylight and has no setting (see celestial-background).

#### Scenario: Language switch
- **WHEN** the user selects "Deutsch (Schweiz)" and saves
- **THEN** the interface switches to Swiss German without a restart

### Requirement: Nightly opt-in
Users SHALL be able to opt in to nightly pre-releases; otherwise only stable releases are offered.

#### Scenario: Opted-in user
- **WHEN** nightly builds are enabled
- **THEN** the updater also considers GitHub pre-releases
