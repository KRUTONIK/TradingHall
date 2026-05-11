import 'package:flutter_bloc/flutter_bloc.dart';
import 'package:retail_loyalty_mobile/data/repositories/loyalty_repository.dart';
import 'package:retail_loyalty_mobile/presentation/offers_bloc/offers_event.dart';
import 'package:retail_loyalty_mobile/presentation/offers_bloc/offers_state.dart';

class OffersBloc extends Bloc<OffersEvent, OffersState> {
  final LoyaltyRepository repository;

  OffersBloc(this.repository) : super(const OffersState()) {
    on<OffersLoadRequested>(_onLoadRequested);
  }

  Future<void> _onLoadRequested(OffersLoadRequested event, Emitter<OffersState> emit) async {
    emit(state.copyWith(isLoading: true, clearError: true));

    String? error;
    final offers = await repository.loadOffers(onError: (message) => error = message);

    emit(OffersState(offers: offers ?? const [], isLoading: false, error: offers == null ? error : null));
  }
}
