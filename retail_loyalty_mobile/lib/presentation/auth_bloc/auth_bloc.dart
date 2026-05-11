import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:retail_loyalty_mobile/components/utils/phone_validator.dart';
import 'package:retail_loyalty_mobile/data/repositories/loyalty_repository.dart';
import 'package:retail_loyalty_mobile/presentation/auth_bloc/auth_event.dart';
import 'package:retail_loyalty_mobile/presentation/auth_bloc/auth_state.dart';

class AuthBloc extends Bloc<AuthEvent, AuthState> {
  final LoyaltyRepository repository;

  AuthBloc(this.repository) : super(const AuthState.checking()) {
    on<AuthStarted>(_onStarted);
    on<AuthPhoneSubmitted>(_onPhoneSubmitted);
    on<AuthCodeSubmitted>(_onCodeSubmitted);
    on<AuthBackToPhoneRequested>(_onBackToPhoneRequested);
    on<AuthLogoutRequested>(_onLogoutRequested);
  }

  Future<void> _onStarted(AuthStarted event, Emitter<AuthState> emit) async {
    final session = await repository.restoreSession();
    if (session == null) {
      emit(const AuthState(step: AuthStep.phone));
    } else {
      emit(AuthState(step: AuthStep.authenticated, session: session));
    }
  }

  Future<void> _onPhoneSubmitted(AuthPhoneSubmitted event, Emitter<AuthState> emit) async {
    final phone = PhoneValidator.normalize(event.phone);
    final validationError = PhoneValidator.validate(phone);
    if (validationError != null) {
      emit(state.copyWith(step: AuthStep.phone, phone: phone, error: validationError));
      return;
    }

    emit(state.copyWith(step: AuthStep.phone, phone: phone, isLoading: true, clearError: true));

    String? error;
    final isSent = await repository.requestCustomerLoginCode(
      phone: phone,
      onError: (message) => error = message,
    );

    if (isSent) {
      emit(state.copyWith(step: AuthStep.code, phone: phone, isLoading: false, clearError: true));
    } else {
      emit(state.copyWith(
        step: AuthStep.phone,
        phone: phone,
        isLoading: false,
        error: error ?? 'Не удалось отправить SMS-код.',
      ));
    }
  }

  Future<void> _onCodeSubmitted(AuthCodeSubmitted event, Emitter<AuthState> emit) async {
    final phone = state.phone;
    final code = event.code.trim();

    if (phone == null || phone.isEmpty) {
      emit(const AuthState(step: AuthStep.phone, error: 'Сначала введите номер телефона.'));
      return;
    }

    if (code.isEmpty) {
      emit(state.copyWith(step: AuthStep.code, error: 'Введите SMS-код.'));
      return;
    }

    emit(state.copyWith(step: AuthStep.code, isLoading: true, clearError: true));

    String? error;
    final session = await repository.confirmCustomerLoginCode(
      phone: phone,
      code: code,
      onError: (message) => error = message,
    );

    if (session != null) {
      emit(AuthState(step: AuthStep.authenticated, session: session, phone: phone));
    } else {
      emit(state.copyWith(
        step: AuthStep.code,
        isLoading: false,
        error: error ?? 'Не удалось подтвердить SMS-код.',
      ));
    }
  }

  void _onBackToPhoneRequested(AuthBackToPhoneRequested event, Emitter<AuthState> emit) {
    emit(AuthState(step: AuthStep.phone, phone: state.phone));
  }

  Future<void> _onLogoutRequested(AuthLogoutRequested event, Emitter<AuthState> emit) async {
    await repository.logout();
    emit(const AuthState(step: AuthStep.phone));
  }
}
