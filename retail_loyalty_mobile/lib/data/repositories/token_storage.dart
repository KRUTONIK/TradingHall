import 'package:retail_loyalty_mobile/domain/models/token_session.dart';
import 'package:shared_preferences/shared_preferences.dart';

class TokenStorage {
  static const _accessTokenKey = 'accessToken';
  static const _expiresAtKey = 'expiresAt';
  static const _roleKey = 'role';
  static const _actorIdKey = 'actorId';
  static const _displayNameKey = 'displayName';

  Future<TokenSession?> read() async {
    final prefs = await SharedPreferences.getInstance();
    final token = prefs.getString(_accessTokenKey);
    final expiresAt = prefs.getString(_expiresAtKey);
    final role = prefs.getString(_roleKey);

    if (token == null || token.isEmpty || expiresAt == null || role == null) {
      return null;
    }

    final session = TokenSession.fromStorageJson({
      'accessToken': token,
      'expiresAt': expiresAt,
      'role': role,
      if (prefs.getString(_actorIdKey) != null) 'actorId': prefs.getString(_actorIdKey)!,
      if (prefs.getString(_displayNameKey) != null) 'displayName': prefs.getString(_displayNameKey)!,
    });

    if (session.isExpired) {
      await clear();
      return null;
    }

    return session;
  }

  Future<void> save(TokenSession session) async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.setString(_accessTokenKey, session.accessToken);
    await prefs.setString(_expiresAtKey, session.expiresAt.toIso8601String());
    await prefs.setString(_roleKey, session.role);

    if (session.actorId == null) {
      await prefs.remove(_actorIdKey);
    } else {
      await prefs.setString(_actorIdKey, session.actorId!);
    }

    if (session.displayName == null) {
      await prefs.remove(_displayNameKey);
    } else {
      await prefs.setString(_displayNameKey, session.displayName!);
    }
  }

  Future<void> clear() async {
    final prefs = await SharedPreferences.getInstance();
    await prefs.remove(_accessTokenKey);
    await prefs.remove(_expiresAtKey);
    await prefs.remove(_roleKey);
    await prefs.remove(_actorIdKey);
    await prefs.remove(_displayNameKey);
  }
}
